using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: Full IAiService coordinator switching between LocalAiProvider
//              (default, offline) and optional Advanced (GeminiAiProvider)
//              with graceful fallback to Local (BR-17), AiRequestLog logging,
//              StudentRiskSnapshot persistence, and High-Risk alerts (Part 4.9).
// Depends on:  T2.1 (entities, INotificationService), T2.2–T2.5 data tables
// Used by:     AiInsightsController (T3.3), T3.2 Dashboards/Reports
// ═══════════════════════════════════════════════════════════════════════════
public class AiService : IAiService
{
    private readonly ApplicationDbContext _db;
    private readonly ILocalAiProvider _local;
    private readonly IAdvancedAiProvider _advanced;
    private readonly INotificationService _notifications;
    private readonly IOptions<AiOptions> _options;
    private readonly ILogger<AiService> _logger;
    private readonly TimeProvider _time;

    public AiService(
        ApplicationDbContext db,
        ILocalAiProvider local,
        IAdvancedAiProvider advanced,
        INotificationService notifications,
        IOptions<AiOptions> options,
        ILogger<AiService> logger,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _local = local;
        _advanced = advanced;
        _notifications = notifications;
        _options = options;
        _logger = logger;
        _time = timeProvider ?? TimeProvider.System;
    }

    private bool UseAdvanced =>
        _options.Value.Mode == AiMode.Advanced
        && !string.IsNullOrWhiteSpace(_options.Value.ApiKey);

    public async Task<RiskScoreResultDto> ComputeRiskAsync(int studentId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var now = _time.GetUtcNow().UtcDateTime;
        var metrics = await BuildAnonymizedRiskMetricsAsync(studentId, now, ct);

        var (result, usedMode, error) = await ExecuteWithFallbackAsync(
            () => _advanced.ComputeRiskAsync(studentId, metrics, now, ct),
            () => _local.ComputeRisk(studentId, metrics, now));

        sw.Stop();

        var previousLevel = await _db.StudentRiskSnapshots.AsNoTracking()
            .Where(s => s.StudentId == studentId)
            .OrderByDescending(s => s.ComputedAt)
            .ThenByDescending(s => s.Id)
            .Select(s => s.Level)
            .FirstOrDefaultAsync(ct);

        _db.StudentRiskSnapshots.Add(new StudentRiskSnapshot
        {
            StudentId = studentId,
            Score = result.Score,
            Level = result.Level,
            ReasonsJson = JsonSerializer.Serialize(result.Reasons),
            ComputedAt = now,
            Mode = usedMode
        });

        // Part 4.9: Notify Admin & active group Teachers when student newly enters High risk
        if (result.Level == RiskLevel.High && previousLevel != RiskLevel.High)
        {
            await StageHighRiskNotificationsAsync(studentId, result, ct);
        }

        await LogRequestAsync(AiRequestType.RiskScore, usedMode, error == null, (int)sw.ElapsedMilliseconds, error, ct);
        return result;
    }

    public async Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (result, usedMode, error) = await ExecuteWithFallbackAsync(
            () => _advanced.SummarizeLectureAsync(text, ct),
            () => _local.SummarizeLecture(text));

        sw.Stop();
        await LogRequestAsync(AiRequestType.SummarizeLecture, usedMode, error == null, (int)sw.ElapsedMilliseconds, error, ct);
        return result;
    }

    public async Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(
        string text,
        int count,
        int topicId,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var (result, usedMode, error) = await ExecuteWithFallbackAsync(
            () => _advanced.GenerateQuestionsAsync(text, count, topicId, ct),
            () => _local.GenerateQuestions(text, count, topicId));

        sw.Stop();
        await LogRequestAsync(AiRequestType.GenerateQuestions, usedMode, error == null, (int)sw.ElapsedMilliseconds, error, ct);
        return result;
    }

    public async Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var topics = await BuildAnonymizedTopicAccuracyAsync(studentId, ct);

        var (result, usedMode, error) = await ExecuteWithFallbackAsync(
            () => _advanced.BuildStudyPlanAsync(studentId, topics, ct),
            () => _local.BuildStudyPlan(studentId, topics));

        sw.Stop();
        await LogRequestAsync(AiRequestType.StudyPlan, usedMode, error == null, (int)sw.ElapsedMilliseconds, error, ct);
        return result;
    }

    private async Task<(T Result, AiMode UsedMode, string? Error)> ExecuteWithFallbackAsync<T>(
        Func<Task<T>> advancedCall,
        Func<T> localCall)
    {
        if (UseAdvanced)
        {
            try
            {
                var adv = await advancedCall();
                return (adv, AiMode.Advanced, null);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Advanced AI provider failed; falling back to Local AI mode (BR-17).");
                var fallback = localCall();
                return (fallback, AiMode.Local, $"Fallback to Local: {ex.Message}");
            }
        }

        if (_options.Value.Mode == AiMode.Advanced && string.IsNullOrWhiteSpace(_options.Value.ApiKey))
        {
            var fallback = localCall();
            return (fallback, AiMode.Local, "Advanced mode configured without API key; executed Local mode.");
        }

        return (localCall(), AiMode.Local, null);
    }

    private async Task<StudentRiskMetricsInput> BuildAnonymizedRiskMetricsAsync(
        int studentId,
        DateTime utcNow,
        CancellationToken ct)
    {
        var window = Math.Max(1, _options.Value.AttendanceWindowSessions);

        var attendances = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .OrderByDescending(a => a.Session.StartAtUtc)
            .Take(window)
            .Select(a => a.Status)
            .ToListAsync(ct);

        var absentCount = attendances.Count(s => s == AttendanceStatus.Absent);
        var lateCount = attendances.Count(s => s == AttendanceStatus.Late);

        var gradesList = new List<(DateTime At, decimal Pct)>();

        var manualGrades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == studentId && g.MaxScore > 0)
            .Select(g => new { g.CreatedAt, Pct = g.Score / g.MaxScore * 100m })
            .ToListAsync(ct);
        gradesList.AddRange(manualGrades.Select(x => (x.CreatedAt, x.Pct)));

        var quizGrades = await _db.QuizAttempts.AsNoTracking()
            .Where(qa => qa.StudentId == studentId
                      && qa.Status == AttemptStatus.Graded
                      && qa.Quiz.TotalPoints > 0)
            .Select(qa => new { At = qa.SubmittedAt ?? qa.StartedAt, Pct = qa.TotalScore / qa.Quiz.TotalPoints * 100m })
            .ToListAsync(ct);
        gradesList.AddRange(quizGrades.Select(x => (x.At, x.Pct ?? 0m)));

        var subGrades = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId
                     && s.Status == SubmissionStatus.Graded
                     && s.Score.HasValue
                     && s.Assignment.MaxScore > 0)
            .Select(s => new { At = s.GradedAt ?? s.SubmittedAt ?? s.CreatedAt, Pct = s.Score!.Value / s.Assignment.MaxScore * 100m })
            .ToListAsync(ct);
        gradesList.AddRange(subGrades.Select(x => (x.At, x.Pct)));

        var orderedGrades = gradesList
            .OrderBy(x => x.At)
            .TakeLast(6)
            .Select(x => decimal.Round(x.Pct, 2))
            .ToList();

        var activeGroupIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.GroupId)
            .ToListAsync(ct);

        var pastDeadlineAssignmentIds = await _db.Assignments.AsNoTracking()
            .Where(a => activeGroupIds.Contains(a.GroupId) && a.DueDate < utcNow)
            .Select(a => a.Id)
            .ToListAsync(ct);

        var submittedIds = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId
                     && pastDeadlineAssignmentIds.Contains(s.AssignmentId)
                     && s.Status != SubmissionStatus.NotSubmitted)
            .Select(s => s.AssignmentId)
            .ToListAsync(ct);

        var missedAssignments = Math.Max(0, pastDeadlineAssignmentIds.Count - submittedIds.Distinct().Count());

        var subs = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status != SubscriptionStatus.Cancelled)
            .Select(s => new
            {
                s.NetAmount,
                s.Status,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m,
                OverdueInstallmentsRemaining = s.Installments
                    .Where(i => i.Status == InstallmentStatus.Overdue)
                    .Sum(i => (decimal?)(i.Amount - i.PaidAmount)) ?? 0m
            })
            .ToListAsync(ct);

        var totalNet = subs.Sum(s => s.NetAmount);
        var totalOverdue = subs.Sum(s =>
            s.OverdueInstallmentsRemaining > 0m
                ? s.OverdueInstallmentsRemaining
                : (s.Status == SubscriptionStatus.Overdue ? Math.Max(0m, s.NetAmount - s.Paid) : 0m));

        return new StudentRiskMetricsInput(
            attendances.Count,
            absentCount,
            lateCount,
            orderedGrades,
            pastDeadlineAssignmentIds.Count,
            missedAssignments,
            totalNet,
            totalOverdue);
    }

    private async Task<IReadOnlyList<TopicAccuracyInput>> BuildAnonymizedTopicAccuracyAsync(int studentId, CancellationToken ct)
    {
        var answers = await _db.AttemptAnswers.AsNoTracking()
            .Where(aa => aa.Attempt.StudentId == studentId
                      && aa.Attempt.Status == AttemptStatus.Graded
                      && aa.Question.TopicId > 0)
            .Select(aa => new
            {
                TopicName = aa.Question.Topic.Name,
                MaxPoints = aa.Question.Points > 0 ? aa.Question.Points : 1m,
                Awarded = aa.AwardedPoints ?? (aa.IsCorrect == true ? aa.Question.Points : 0m)
            })
            .ToListAsync(ct);

        return answers
            .GroupBy(a => a.TopicName)
            .Select(g =>
            {
                var totalMax = g.Sum(x => x.MaxPoints);
                var totalAwarded = g.Sum(x => x.Awarded);
                var pct = totalMax > 0m ? decimal.Round(totalAwarded / totalMax * 100m, 1) : 0m;
                return new TopicAccuracyInput(g.Key, pct, g.Count());
            })
            .ToList();
    }

    private async Task StageHighRiskNotificationsAsync(int studentId, RiskScoreResultDto result, CancellationToken ct)
    {
        var studentName = await _db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => s.FullName)
            .FirstOrDefaultAsync(ct) ?? $"Student #{studentId}";

        var adminUserIds = await _db.Users.AsNoTracking()
            .Where(u => u.IsActive && !u.IsDeleted && _db.UserRoles.Any(ur =>
                ur.UserId == u.Id && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == nameof(RoleName.Admin))))
            .Select(u => u.Id)
            .ToListAsync(ct);

        var teacherUserIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.Group.Teacher.UserId)
            .Distinct()
            .ToListAsync(ct);

        var recipients = adminUserIds.Concat(teacherUserIds)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        var reasonSummary = string.Join(" | ", result.Reasons.Take(2));
        var title = "تنبيه مؤشر الخطر المرتفع / High Risk Alert";
        var message = $"الطالب {studentName} سجل مستوى خطر مرتفع ({result.Score}/100): {reasonSummary}";

        foreach (var uid in recipients)
        {
            _notifications.StageInApp(uid, title, message, NotificationType.RiskAlert, "/AiInsights");
        }
    }

    private async Task LogRequestAsync(
        AiRequestType type,
        AiMode mode,
        bool success,
        int durationMs,
        string? error,
        CancellationToken ct)
    {
        _db.AiRequestLogs.Add(new AiRequestLog
        {
            Type = type,
            Mode = mode,
            Success = success,
            DurationMs = durationMs,
            ErrorMessage = error != null && error.Length > 450 ? error[..450] : error
        });

        await _db.SaveChangesAsync(ct);
    }
}
