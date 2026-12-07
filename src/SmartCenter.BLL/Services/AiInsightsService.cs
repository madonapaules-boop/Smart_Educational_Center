using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: AiInsightsService powering Admin/Teacher AI Insights dashboard
//              (BR-04 scoped), batch risk recomputation, AiRequestLog viewer,
//              and reviewed AI question saving into Question Bank (FR46).
// ═══════════════════════════════════════════════════════════════════════════
public class AiInsightsService : IAiInsightsService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAiService _aiService;
    private readonly IAuditService _audit;

    public AiInsightsService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IAiService aiService,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _aiService = aiService;
        _audit = audit;
    }

    private bool IsAdminOrTeacher =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));

    public async Task<ServiceResult<PagedResult<StudentRiskListItemDto>>> GetRiskInsightsPagedAsync(
        string? search,
        int? groupId,
        RiskLevel? level,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!IsAdminOrTeacher)
            return ServiceResult<PagedResult<StudentRiskListItemDto>>.Forbidden();

        var (page, size) = PagedResult<StudentRiskListItemDto>.Normalize(pageNumber, pageSize);

        var studentQuery = _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted)
            .AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            studentQuery = studentQuery.Where(s => s.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active && e.Group.TeacherId == tid));
        }

        if (groupId.HasValue)
        {
            studentQuery = studentQuery.Where(s => s.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active && e.GroupId == groupId.Value));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            studentQuery = studentQuery.Where(s =>
                s.FullName.Contains(term) || s.StudentCode.Contains(term));
        }

        var students = await studentQuery
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.StudentCode,
                LatestSnapshot = s.RiskSnapshots
                    .OrderByDescending(r => r.ComputedAt)
                    .ThenByDescending(r => r.Id)
                    .Select(r => new
                    {
                        r.Score,
                        r.Level,
                        r.ReasonsJson,
                        r.Mode,
                        r.ComputedAt
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var mapped = students.Select(s =>
        {
            var reasons = DeserializeReasons(s.LatestSnapshot?.ReasonsJson);
            return new StudentRiskListItemDto(
                s.Id,
                s.FullName,
                s.StudentCode,
                s.LatestSnapshot?.Score,
                s.LatestSnapshot?.Level,
                reasons,
                s.LatestSnapshot?.Mode ?? AiMode.Local,
                s.LatestSnapshot?.ComputedAt);
        });

        if (level.HasValue)
        {
            mapped = mapped.Where(x => x.Level == level.Value);
        }

        var ordered = mapped
            .OrderByDescending(x => x.Score ?? -1)
            .ThenBy(x => x.StudentName)
            .ToList();

        var totalCount = ordered.Count;
        var items = ordered
            .Skip((page - 1) * size)
            .Take(size)
            .ToList();

        return ServiceResult<PagedResult<StudentRiskListItemDto>>.Success(new PagedResult<StudentRiskListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        });
    }

    public async Task<ServiceResult<int>> RefreshRiskScoresAsync(int? groupId = null, CancellationToken ct = default)
    {
        if (!IsAdminOrTeacher)
            return ServiceResult<int>.Forbidden();

        var studentQuery = _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted)
            .AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            studentQuery = studentQuery.Where(s => s.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active && e.Group.TeacherId == tid));
        }

        if (groupId.HasValue)
        {
            studentQuery = studentQuery.Where(s => s.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active && e.GroupId == groupId.Value));
        }

        var studentIds = await studentQuery.Select(s => s.Id).ToListAsync(ct);

        foreach (var sid in studentIds)
        {
            await _aiService.ComputeRiskAsync(sid, ct);
        }

        return ServiceResult<int>.Success(studentIds.Count);
    }

    public async Task<IReadOnlyList<AiRequestLogItemDto>> GetRecentLogsAsync(int take = 20, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return Array.Empty<AiRequestLogItemDto>();

        return await _db.AiRequestLogs.AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Take(Math.Clamp(take, 1, 50))
            .Select(l => new AiRequestLogItemDto(
                l.Id,
                l.Type,
                l.Mode,
                l.Success,
                l.DurationMs,
                l.ErrorMessage,
                l.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!IsAdminOrTeacher)
            return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }

        return await query
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetTopicOptionsAsync(CancellationToken ct = default)
    {
        if (!IsAdminOrTeacher)
            return Array.Empty<LookupOptionDto>();

        var query = _db.Topics.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(t => t.Course.Groups.Any(g => g.TeacherId == tid));
        }

        return await query
            .OrderBy(t => t.Course.Name)
            .ThenBy(t => t.Name)
            .Select(t => new LookupOptionDto(t.Id, $"{t.Course.Name} — {t.Name}"))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<int>> SaveReviewedQuestionsAsync(
        IReadOnlyList<ReviewedAiQuestionSaveDto> questions,
        CancellationToken ct = default)
    {
        if (!IsAdminOrTeacher)
            return ServiceResult<int>.Forbidden();

        if (questions.Count == 0)
            return ServiceResult<int>.Validation("Select at least one reviewed question to save.");

        var topicIds = questions.Select(q => q.TopicId).Distinct().ToList();
        var validTopics = await _db.Topics.AsNoTracking()
            .Where(t => topicIds.Contains(t.Id))
            .Select(t => new { t.Id, t.CourseId })
            .ToListAsync(ct);

        if (validTopics.Count != topicIds.Count)
            return ServiceResult<int>.Validation("One or more selected topics do not exist.");

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            var teacherCourseIds = await _db.Groups.AsNoTracking()
                .Where(g => g.TeacherId == tid)
                .Select(g => g.CourseId)
                .Distinct()
                .ToListAsync(ct);

            if (validTopics.Any(t => !teacherCourseIds.Contains(t.CourseId)))
                return ServiceResult<int>.Forbidden("You can only save questions into topics for courses you teach.");
        }

        var createdByTeacherId = _currentUser.TeacherId;
        if (!createdByTeacherId.HasValue)
        {
            var fallbackCourseId = validTopics[0].CourseId;
            createdByTeacherId = await _db.Groups.AsNoTracking()
                .Where(g => g.CourseId == fallbackCourseId)
                .Select(g => (int?)g.TeacherId)
                .FirstOrDefaultAsync(ct) ?? 0;
        }
        var saved = 0;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        foreach (var item in questions)
        {
            var qText = item.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(qText))
                continue;

            var q = new Question
            {
                TopicId = item.TopicId,
                Type = item.Type,
                Text = qText,
                Difficulty = item.Difficulty,
                Points = item.Points > 0m ? decimal.Round(item.Points, 2) : 1m,
                CreatedByTeacherId = createdByTeacherId.Value,
                IsAiGenerated = true,
                IsDeleted = false
            };

            if (item.Type != QuestionType.Written)
            {
                var cleanOpts = item.Options
                    .Where(o => !string.IsNullOrWhiteSpace(o))
                    .Select(o => o.Trim())
                    .ToList();

                if (cleanOpts.Count < 2)
                    return ServiceResult<int>.Validation($"Question '{qText}' must have at least 2 options.");

                var correctIdx = Math.Clamp(item.CorrectOptionIndex, 0, cleanOpts.Count - 1);
                for (var i = 0; i < cleanOpts.Count; i++)
                {
                    q.Options.Add(new QuestionOption
                    {
                        Text = cleanOpts[i],
                        IsCorrect = i == correctIdx,
                        Order = i + 1
                    });
                }
            }

            _db.Questions.Add(q);
            saved++;
        }

        if (saved == 0)
            return ServiceResult<int>.Validation("No valid questions were provided to save.");

        await _db.SaveChangesAsync(ct);
        _audit.Stage("AiQuestionsSaved", nameof(Question), saved.ToString(), null,
            new { SavedCount = saved, TopicIds = topicIds });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(saved);
    }

    private static IReadOnlyList<string> DeserializeReasons(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Array.Empty<string>();

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (JsonException)
        {
            return Array.Empty<string>();
        }
    }
}
