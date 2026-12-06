using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: DashboardService providing role-scoped KPIs & widgets for all
//              5 roles (Part 4.1–4.5, FR41, BR-04, BR-12, BR-14).
// ═══════════════════════════════════════════════════════════════════════════
public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IParentPortalService _parentPortal;

    public DashboardService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IParentPortalService parentPortal)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _parentPortal = parentPortal;
    }

    public async Task<ServiceResult<AdminDashboardDto>> GetAdminDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<AdminDashboardDto>.Forbidden();

        var nowUtc = DateTime.UtcNow;
        var todayCairo = CairoTimeConverter.ToCairo(nowUtc).Date;
        var todayStartUtc = CairoTimeConverter.ToUtc(todayCairo);
        var todayEndUtc = CairoTimeConverter.ToUtc(todayCairo.AddDays(1));
        var monthStartUtc = CairoTimeConverter.ToUtc(new DateTime(todayCairo.Year, todayCairo.Month, 1));

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var activeStudentsCount = await _db.Students.AsNoTracking().CountAsync(s => !s.IsDeleted, ct);
        var activeGroupsCount = await _db.Groups.AsNoTracking().CountAsync(g => g.IsActive, ct);

        var todaySessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled && s.StartAtUtc >= todayStartUtc && s.StartAtUtc < todayEndUtc)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new DashboardSessionItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.Teacher.FullName,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status))
            .ToListAsync(ct);

        var attStats = await _db.Attendances.AsNoTracking()
            .Where(a => !a.Student.IsDeleted)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Attended = g.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late)
            })
            .FirstOrDefaultAsync(ct);

        var attendanceRate = attStats == null || attStats.Total == 0
            ? 0m
            : decimal.Round((attStats.Attended * 100m) / attStats.Total, 1);

        var monthlyIncome = await _db.Payments.AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Completed && p.PaidAt >= monthStartUtc && p.PaidAt < todayEndUtc)
            .SumAsync(p => (decimal?)p.Amount, ct) ?? 0m;

        var overdueTotal = await _db.Installments.AsNoTracking()
            .Where(i => i.Subscription.Status != SubscriptionStatus.Cancelled
                        && i.PaidAmount < i.Amount
                        && (i.Status == InstallmentStatus.Overdue || i.DueDate < todayStartUtc))
            .SumAsync(i => (decimal?)(i.Amount - i.PaidAmount), ct) ?? 0m;

        var latestSnapshots = await _db.StudentRiskSnapshots.AsNoTracking()
            .Where(r => !r.Student.IsDeleted)
            .OrderByDescending(r => r.ComputedAt)
            .Select(r => new
            {
                r.StudentId,
                StudentName = r.Student.FullName,
                r.Student.StudentCode,
                r.Score,
                r.Level,
                r.ComputedAt
            })
            .ToListAsync(ct);

        var latestPerStudent = latestSnapshots
            .GroupBy(r => r.StudentId)
            .Select(g => g.First())
            .ToList();

        var highRisk = latestPerStudent
            .Where(r => r.Level == RiskLevel.High)
            .OrderByDescending(r => r.Score ?? 0)
            .Take(10)
            .Select(r => new DashboardRiskAlertDto(r.StudentId, r.StudentName, r.StudentCode, r.Score, r.Level, r.ComputedAt))
            .ToList();

        var pendingRegs = await _db.RegistrationRequests.AsNoTracking()
            .CountAsync(r => r.Status == RegistrationStatus.Pending, ct);

        return ServiceResult<AdminDashboardDto>.Success(new AdminDashboardDto
        {
            ActiveStudentsCount = activeStudentsCount,
            ActiveGroupsCount = activeGroupsCount,
            TodaySessionsCount = todaySessions.Count,
            OverallAttendanceRatePercent = attendanceRate,
            MonthlyIncome = decimal.Round(monthlyIncome, 2),
            OverdueTotal = decimal.Round(overdueTotal, 2),
            HighRiskStudentsCount = latestPerStudent.Count(r => r.Level == RiskLevel.High),
            PendingRegistrationsCount = pendingRegs,
            CurrencyLabel = currency,
            TodaySessions = todaySessions,
            HighRiskAlerts = highRisk
        });
    }

    public async Task<ServiceResult<TeacherDashboardDto>> GetTeacherDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Teacher)) || !_currentUser.TeacherId.HasValue)
            return ServiceResult<TeacherDashboardDto>.Forbidden();

        var teacherId = _currentUser.TeacherId.Value;
        var todayCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow).Date;
        var todayStartUtc = CairoTimeConverter.ToUtc(todayCairo);
        var todayEndUtc = CairoTimeConverter.ToUtc(todayCairo.AddDays(1));

        var ownGroupIds = await _db.Groups.AsNoTracking()
            .Where(g => g.TeacherId == teacherId && g.IsActive)
            .Select(g => g.Id)
            .ToListAsync(ct);

        var todaySessions = await _db.Sessions.AsNoTracking()
            .Where(s => ownGroupIds.Contains(s.GroupId)
                        && s.Status != SessionStatus.Cancelled
                        && s.StartAtUtc >= todayStartUtc
                        && s.StartAtUtc < todayEndUtc)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new DashboardSessionItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.Teacher.FullName,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status))
            .ToListAsync(ct);

        var pendingAssignments = await _db.AssignmentSubmissions.AsNoTracking()
            .CountAsync(s => ownGroupIds.Contains(s.Assignment.GroupId) && s.Status == SubmissionStatus.Submitted, ct);

        var pendingWrittenQuizAttempts = await _db.QuizAttempts.AsNoTracking()
            .CountAsync(qa => ownGroupIds.Contains(qa.Quiz.GroupId)
                              && (qa.Status == AttemptStatus.Submitted || qa.Status == AttemptStatus.AutoSubmitted)
                              && qa.Answers.Any(ans => ans.Question.Type == QuestionType.Written && !ans.AwardedPoints.HasValue), ct);

        var ownStudentIds = await _db.Enrollments.AsNoTracking()
            .Where(e => ownGroupIds.Contains(e.GroupId) && e.Status == EnrollmentStatus.Active && !e.Student.IsDeleted)
            .Select(e => e.StudentId)
            .Distinct()
            .ToListAsync(ct);

        var rawRisks = await _db.StudentRiskSnapshots.AsNoTracking()
            .Where(r => ownStudentIds.Contains(r.StudentId))
            .OrderByDescending(r => r.ComputedAt)
            .Select(r => new
            {
                r.StudentId,
                StudentName = r.Student.FullName,
                r.Student.StudentCode,
                r.Score,
                r.Level,
                r.ComputedAt
            })
            .ToListAsync(ct);

        var atRisk = rawRisks
            .GroupBy(r => r.StudentId)
            .Select(g => g.First())
            .Where(r => r.Level == RiskLevel.High || r.Level == RiskLevel.Medium)
            .OrderByDescending(r => r.Score ?? 0)
            .Take(10)
            .Select(r => new DashboardRiskAlertDto(r.StudentId, r.StudentName, r.StudentCode, r.Score, r.Level, r.ComputedAt))
            .ToList();

        return ServiceResult<TeacherDashboardDto>.Success(new TeacherDashboardDto
        {
            OwnGroupsCount = ownGroupIds.Count,
            TodaySessionsCount = todaySessions.Count,
            PendingAssignmentGradingsCount = pendingAssignments,
            PendingWrittenQuizGradingsCount = pendingWrittenQuizAttempts,
            AtRiskStudentsCount = atRisk.Count,
            TodaySessions = todaySessions,
            AtRiskStudents = atRisk
        });
    }

    public async Task<ServiceResult<AssistantDashboardDto>> GetAssistantDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<AssistantDashboardDto>.Forbidden();

        var todayCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow).Date;
        var todayStartUtc = CairoTimeConverter.ToUtc(todayCairo);
        var todayEndUtc = CairoTimeConverter.ToUtc(todayCairo.AddDays(1));

        var todaySessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled && s.StartAtUtc >= todayStartUtc && s.StartAtUtc < todayEndUtc)
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new DashboardSessionItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.Teacher.FullName,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status))
            .ToListAsync(ct);

        var overdueCount = await _db.Installments.AsNoTracking()
            .CountAsync(i => i.Subscription.Status != SubscriptionStatus.Cancelled
                             && i.PaidAmount < i.Amount
                             && (i.Status == InstallmentStatus.Overdue || i.DueDate < todayStartUtc), ct);

        return ServiceResult<AssistantDashboardDto>.Success(new AssistantDashboardDto
        {
            TodaySessionsCount = todaySessions.Count,
            OpenOverdueInstallmentsCount = overdueCount,
            CanTakeAttendance = await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct),
            CanRecordPayments = await _ownership.HasAssistantPermissionAsync("CanRecordPayments", ct),
            CanViewStudents = await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct),
            CanManageSchedule = await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct),
            CanViewReports = await _ownership.HasAssistantPermissionAsync("CanViewReports", ct),
            TodaySessions = todaySessions
        });
    }

    public async Task<ServiceResult<StudentDashboardDto>> GetStudentDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<StudentDashboardDto>.Forbidden();

        var studentId = _currentUser.StudentId.Value;
        var nowUtc = DateTime.UtcNow;

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var activeGroupIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.GroupId)
            .ToListAsync(ct);

        var upcomingSessions = await _db.Sessions.AsNoTracking()
            .Where(s => activeGroupIds.Contains(s.GroupId)
                        && s.Status != SessionStatus.Cancelled
                        && s.EndAtUtc >= nowUtc)
            .OrderBy(s => s.StartAtUtc)
            .Take(6)
            .Select(s => new DashboardSessionItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.Teacher.FullName,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status))
            .ToListAsync(ct);

        var attCounts = await _db.Attendances.AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Attended = g.Count(a => a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late)
            })
            .FirstOrDefaultAsync(ct);

        var attRate = attCounts == null || attCounts.Total == 0
            ? 100m
            : decimal.Round((attCounts.Attended * 100m) / attCounts.Total, 1);

        var subs = await _db.Subscriptions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status != SubscriptionStatus.Cancelled)
            .Select(s => new
            {
                s.NetAmount,
                Paid = s.Payments.Where(p => p.Status == PaymentStatus.Completed).Sum(p => (decimal?)p.Amount) ?? 0m
            })
            .ToListAsync(ct);

        var remainingDues = decimal.Round(subs.Sum(s => Math.Max(0m, s.NetAmount - s.Paid)), 2);

        var pendingAssignments = await _db.Assignments.AsNoTracking()
            .Where(a => activeGroupIds.Contains(a.GroupId)
                        && !a.Submissions.Any(s => s.StudentId == studentId && s.Status != SubmissionStatus.NotSubmitted))
            .OrderBy(a => a.DueDate)
            .Take(6)
            .Select(a => new DashboardPendingAssignmentDto(a.Id, a.Title, a.Group.Name, a.DueDate, a.MaxScore))
            .ToListAsync(ct);

        var publishedQuizzes = await _db.Quizzes.AsNoTracking()
            .Where(q => activeGroupIds.Contains(q.GroupId)
                        && q.Status == QuizStatus.Published
                        && q.StartAt <= nowUtc
                        && q.EndAt >= nowUtc)
            .OrderBy(q => q.EndAt)
            .Take(6)
            .Select(q => new
            {
                q.Id,
                q.Title,
                GroupName = q.Group.Name,
                q.Type,
                q.DurationMinutes,
                q.EndAt,
                q.MaxAttempts,
                AttemptsUsed = q.Attempts.Count(a => a.StudentId == studentId)
            })
            .ToListAsync(ct);

        var availableQuizzes = publishedQuizzes
            .Select(q => new DashboardAvailableQuizDto(q.Id, q.Title, q.GroupName, q.Type, q.DurationMinutes, q.EndAt, q.AttemptsUsed, q.MaxAttempts))
            .ToList();

        var recentAssignmentGrades = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && s.Status == SubmissionStatus.Graded && s.Score.HasValue)
            .OrderByDescending(s => s.GradedAt)
            .Take(5)
            .Select(s => new DashboardRecentGradeDto(
                "Assignment",
                s.Assignment.Title,
                s.Assignment.Group.Name,
                s.Score!.Value,
                s.Assignment.MaxScore,
                s.GradedAt ?? s.UpdatedAt ?? s.CreatedAt))
            .ToListAsync(ct);

        var recentQuizGrades = await _db.QuizAttempts.AsNoTracking()
            .Where(qa => qa.StudentId == studentId && qa.Status == AttemptStatus.Graded && qa.TotalScore.HasValue)
            .OrderByDescending(qa => qa.SubmittedAt)
            .Take(5)
            .Select(qa => new DashboardRecentGradeDto(
                qa.Quiz.Type.ToString(),
                qa.Quiz.Title,
                qa.Quiz.Group.Name,
                qa.TotalScore!.Value,
                qa.Quiz.TotalPoints,
                qa.SubmittedAt ?? qa.StartedAt))
            .ToListAsync(ct);

        var recentGrades = recentAssignmentGrades
            .Concat(recentQuizGrades)
            .OrderByDescending(g => g.DateUtc)
            .Take(6)
            .ToList();

        var unreadCount = string.IsNullOrWhiteSpace(_currentUser.UserId)
            ? 0
            : await _db.Notifications.AsNoTracking().CountAsync(n => n.UserId == _currentUser.UserId && !n.IsRead, ct);

        return ServiceResult<StudentDashboardDto>.Success(new StudentDashboardDto
        {
            EnrolledGroupsCount = activeGroupIds.Count,
            AttendanceRatePercent = attRate,
            RemainingDues = remainingDues,
            CurrencyLabel = currency,
            UnreadNotificationsCount = unreadCount,
            UpcomingSessions = upcomingSessions,
            PendingAssignments = pendingAssignments,
            AvailableQuizzes = availableQuizzes,
            RecentGrades = recentGrades
        });
    }

    public async Task<ServiceResult<ParentDashboardDto>> GetParentDashboardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Parent)) || !_currentUser.ParentId.HasValue)
            return ServiceResult<ParentDashboardDto>.Forbidden();

        var currency = await _db.Centers.AsNoTracking()
            .Select(c => c.CurrencyLabel)
            .FirstOrDefaultAsync(ct) ?? "EGP";

        var children = await _parentPortal.GetMyChildrenAsync(ct);

        var unreadCount = string.IsNullOrWhiteSpace(_currentUser.UserId)
            ? 0
            : await _db.Notifications.AsNoTracking().CountAsync(n => n.UserId == _currentUser.UserId && !n.IsRead, ct);

        return ServiceResult<ParentDashboardDto>.Success(new ParentDashboardDto
        {
            CurrencyLabel = currency,
            UnreadNotificationsCount = unreadCount,
            Children = children
        });
    }
}
