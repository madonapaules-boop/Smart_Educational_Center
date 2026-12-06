using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: DONE
// What exists: QuizService implementing quiz/exam builder (Draft/Published/Closed,
//              BR-18 structural lock once attempts exist or published), timed
//              student attempt runner with page-reload resume, AJAX autosave,
//              server-enforced timeout auto-submit (BR-05, D-19), idempotent
//              double-submit (BR-05), objective auto-grading & written manual
//              grading (BR-06, BR-10 RowVersion, BR-16 AuditLog, Part 4.9 alerts),
//              answer review, and exam analytics (grade distribution + hardest Qs).
// What is left:// TODO(T3.1): send quiz published & result emails via IEmailSender
// Depends on:  T2.1 (entities, IOwnershipService, IAuditService, INotificationService), T2.2 (groups)
// Used by:     QuizzesController (T2.4), GradebookService (T2.4), T3.2 (dashboards), T3.3 (AI)
// ═══════════════════════════════════════════════════════════════════════════
public class QuizService : IQuizService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly TimeProvider _time;

    public QuizService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IAuditService audit,
        INotificationService notifications,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _audit = audit;
        _notifications = notifications;
        _time = timeProvider ?? TimeProvider.System;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public async Task<PagedResult<QuizListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        QuizStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return new PagedResult<QuizListItemDto>();

        var (page, size) = PagedResult<QuizListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Quizzes.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(q => q.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(q => q.Status != QuizStatus.Draft
                                  && q.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(q => q.Status != QuizStatus.Draft
                                  && q.Group.Enrollments.Any(e =>
                                      e.Status == EnrollmentStatus.Active
                                      && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }
        else if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<QuizListItemDto>();
        }

        if (groupId.HasValue)
            query = query.Where(q => q.GroupId == groupId.Value);

        if (status.HasValue)
            query = query.Where(q => q.Status == status.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(q => q.Title.Contains(term) || q.Group.Name.Contains(term));
        }

        var totalCount = await query.CountAsync(ct);

        var rows = await query
            .OrderByDescending(q => q.StartAt)
            .ThenByDescending(q => q.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(q => new
            {
                q.Id,
                q.GroupId,
                GroupName = q.Group.Name,
                CourseName = q.Group.Course.Name,
                q.Title,
                q.Type,
                q.DurationMinutes,
                q.TotalPoints,
                q.StartAt,
                q.EndAt,
                q.MaxAttempts,
                q.Status,
                QuestionCount = q.QuizQuestions.Count,
                AttemptCount = q.Attempts.Count
            })
            .ToListAsync(ct);

        var quizIds = rows.Select(r => r.Id).ToList();
        Dictionary<int, (int Used, int? InProgressId, int? LatestId, AttemptStatus? LatestStatus, decimal? BestScore)> myByQuiz = new();

        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue && quizIds.Count > 0)
        {
            var sid = _currentUser.StudentId.Value;
            var myAttempts = await _db.QuizAttempts.AsNoTracking()
                .Where(a => quizIds.Contains(a.QuizId) && a.StudentId == sid)
                .OrderByDescending(a => a.AttemptNumber)
                .Select(a => new { a.Id, a.QuizId, a.Status, a.TotalScore })
                .ToListAsync(ct);

            foreach (var grp in myAttempts.GroupBy(a => a.QuizId))
            {
                var latest = grp.First();
                var inProgress = grp.FirstOrDefault(x => x.Status == AttemptStatus.InProgress);
                var best = grp.Where(x => x.TotalScore.HasValue).Select(x => x.TotalScore).Max();
                myByQuiz[grp.Key] = (grp.Count(), inProgress?.Id, latest.Id, latest.Status, best);
            }
        }

        var items = rows.Select(r =>
        {
            var hasMy = myByQuiz.TryGetValue(r.Id, out var my);
            return new QuizListItemDto(
                r.Id,
                r.GroupId,
                r.GroupName,
                r.CourseName,
                r.Title,
                r.Type,
                r.DurationMinutes,
                r.TotalPoints,
                r.StartAt,
                r.EndAt,
                r.MaxAttempts,
                r.Status,
                r.QuestionCount,
                r.AttemptCount,
                hasMy ? my.Used : 0,
                hasMy ? my.InProgressId : null,
                hasMy ? my.LatestId : null,
                hasMy ? my.LatestStatus : null,
                hasMy ? my.BestScore : null);
        }).ToList();

        return new PagedResult<QuizListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<QuizDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<QuizDetailDto>.Forbidden();

        var quiz = await _db.Quizzes.AsNoTracking()
            .Where(q => q.Id == id)
            .Select(q => new
            {
                q.Id,
                q.GroupId,
                GroupName = q.Group.Name,
                CourseId = q.Group.CourseId,
                CourseName = q.Group.Course.Name,
                TeacherName = q.Group.Teacher.FullName,
                q.Title,
                q.Type,
                q.DurationMinutes,
                q.TotalPoints,
                q.StartAt,
                q.EndAt,
                q.MaxAttempts,
                q.ShuffleQuestions,
                q.ShuffleOptions,
                q.Status,
                AttemptCount = q.Attempts.Count
            })
            .FirstOrDefaultAsync(ct);

        if (quiz == null)
            return ServiceResult<QuizDetailDto>.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessQuizAsync(id, ct))
            return ServiceResult<QuizDetailDto>.Forbidden();

        if (_currentUser.IsInRole(nameof(RoleName.Student)) && quiz.Status == QuizStatus.Draft)
            return ServiceResult<QuizDetailDto>.Forbidden();

        var isStaff = CanManageQuizzes();

        var questions = isStaff
            ? await _db.QuizQuestions.AsNoTracking()
                .Where(qq => qq.QuizId == id)
                .OrderBy(qq => qq.Order)
                .Select(qq => new QuizQuestionItemDto(
                    qq.Id,
                    qq.QuestionId,
                    qq.Order,
                    qq.Question.Points,
                    qq.PointsOverride,
                    qq.PointsOverride ?? qq.Question.Points,
                    qq.Question.Type,
                    qq.Question.Difficulty,
                    qq.Question.Topic.Name,
                    qq.Question.Text,
                    qq.Question.Options
                        .OrderBy(o => o.Order)
                        .Select(o => new QuestionOptionDto(o.Id, o.Text, o.IsCorrect, o.Order))
                        .ToList()))
                .ToListAsync(ct)
            : new List<QuizQuestionItemDto>();

        var attemptsQuery = _db.QuizAttempts.AsNoTracking().Where(a => a.QuizId == id);
        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            attemptsQuery = attemptsQuery.Where(a => a.StudentId == sid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            attemptsQuery = attemptsQuery.Where(a => _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == a.StudentId));
        }

        var attemptEntities = await attemptsQuery
            .Include(a => a.Student)
            .Include(a => a.Answers)
                .ThenInclude(ans => ans.Question)
            .OrderByDescending(a => a.StartedAt)
            .ToListAsync(ct);

        var attempts = attemptEntities.Select(a => new AttemptSummaryRowDto(
            a.Id,
            a.QuizId,
            a.StudentId,
            a.Student.FullName,
            a.Student.StudentCode,
            a.AttemptNumber,
            a.Status,
            a.StartedAt,
            a.SubmittedAt,
            a.TotalScore,
            quiz.TotalPoints,
            a.Answers.Count(ans => ans.Question.Type == QuestionType.Written && !ans.AwardedPoints.HasValue),
            Convert.ToBase64String(a.RowVersion)))
            .ToList();

        return ServiceResult<QuizDetailDto>.Success(new QuizDetailDto
        {
            Id = quiz.Id,
            GroupId = quiz.GroupId,
            GroupName = quiz.GroupName,
            CourseId = quiz.CourseId,
            CourseName = quiz.CourseName,
            TeacherName = quiz.TeacherName,
            Title = quiz.Title,
            Type = quiz.Type,
            DurationMinutes = quiz.DurationMinutes,
            TotalPoints = quiz.TotalPoints,
            StartAtUtc = quiz.StartAt,
            EndAtUtc = quiz.EndAt,
            MaxAttempts = quiz.MaxAttempts,
            ShuffleQuestions = quiz.ShuffleQuestions,
            ShuffleOptions = quiz.ShuffleOptions,
            Status = quiz.Status,
            IsStructureLocked = quiz.Status != QuizStatus.Draft || quiz.AttemptCount > 0,
            AttemptCount = quiz.AttemptCount,
            Questions = questions,
            Attempts = isStaff ? attempts : Array.Empty<AttemptSummaryRowDto>(),
            MyAttempts = isStaff ? Array.Empty<AttemptSummaryRowDto>() : attempts
        });
    }

    public async Task<ServiceResult<int>> CreateAsync(QuizFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult<int>.Forbidden();

        if (!await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
            return ServiceResult<int>.Forbidden("You do not own this group.");

        var validation = ValidateQuizForm(dto, out var startUtc, out var endUtc);
        if (validation != null)
            return ServiceResult<int>.Validation(validation);

        var quiz = new Quiz
        {
            GroupId = dto.GroupId,
            Title = dto.Title.Trim(),
            Type = dto.Type,
            DurationMinutes = dto.DurationMinutes,
            TotalPoints = 0m,
            StartAt = startUtc,
            EndAt = endUtc,
            MaxAttempts = dto.MaxAttempts,
            ShuffleQuestions = dto.ShuffleQuestions,
            ShuffleOptions = dto.ShuffleOptions,
            Status = QuizStatus.Draft
        };

        _db.Quizzes.Add(quiz);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<int>.Success(quiz.Id);
    }

    public async Task<ServiceResult> UpdateAsync(QuizFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes
            .Include(q => q.Attempts)
            .FirstOrDefaultAsync(q => q.Id == dto.Id, ct);

        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct) || !await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
            return ServiceResult.Forbidden();

        var validation = ValidateQuizForm(dto, out var startUtc, out var endUtc);
        if (validation != null)
            return ServiceResult.Validation(validation);

        // BR-18: Quiz structure & core parameters locked once attempts exist or published
        var hasAttempts = quiz.Attempts.Count > 0;
        if (hasAttempts || quiz.Status != QuizStatus.Draft)
        {
            var structureChanged =
                quiz.GroupId != dto.GroupId ||
                quiz.Type != dto.Type ||
                quiz.DurationMinutes != dto.DurationMinutes ||
                quiz.MaxAttempts != dto.MaxAttempts ||
                quiz.ShuffleQuestions != dto.ShuffleQuestions ||
                quiz.ShuffleOptions != dto.ShuffleOptions;

            if (structureChanged)
                return ServiceResult.Validation("Quiz settings and questions are locked after publishing or once attempts exist (BR-18).");
        }

        quiz.GroupId = dto.GroupId;
        quiz.Title = dto.Title.Trim();
        quiz.Type = dto.Type;
        quiz.DurationMinutes = dto.DurationMinutes;
        quiz.StartAt = startUtc;
        quiz.EndAt = endUtc;
        quiz.MaxAttempts = dto.MaxAttempts;
        quiz.ShuffleQuestions = dto.ShuffleQuestions;
        quiz.ShuffleOptions = dto.ShuffleOptions;

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> AddQuestionAsync(QuizQuestionAddDto dto, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes
            .Include(q => q.Group)
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
            .Include(q => q.Attempts)
            .FirstOrDefaultAsync(q => q.Id == dto.QuizId, ct);

        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct))
            return ServiceResult.Forbidden();

        // BR-18
        if (quiz.Status != QuizStatus.Draft || quiz.Attempts.Count > 0)
            return ServiceResult.Validation("Cannot modify quiz questions after publishing or once attempts exist (BR-18).");

        var question = await _db.Questions
            .Include(q => q.Topic)
            .FirstOrDefaultAsync(q => q.Id == dto.QuestionId && !q.IsDeleted, ct);

        if (question == null)
            return ServiceResult.NotFound("Question not found in bank.");

        if (question.Topic.CourseId != quiz.Group.CourseId)
            return ServiceResult.Validation("Question belongs to a different course than the quiz's group.");

        if (quiz.QuizQuestions.Any(qq => qq.QuestionId == dto.QuestionId))
            return ServiceResult.Validation("This question is already included in the quiz.");

        if (dto.PointsOverride.HasValue && dto.PointsOverride.Value <= 0m)
            return ServiceResult.Validation("Points override must be greater than zero.");

        var nextOrder = dto.Order.HasValue && dto.Order.Value > 0
            ? dto.Order.Value
            : (quiz.QuizQuestions.Count == 0 ? 1 : quiz.QuizQuestions.Max(qq => qq.Order) + 1);

        var qqEntity = new QuizQuestion
        {
            QuizId = quiz.Id,
            QuestionId = question.Id,
            Order = nextOrder,
            PointsOverride = dto.PointsOverride.HasValue ? Math.Round(dto.PointsOverride.Value, 2) : null,
            Question = question
        };

        quiz.QuizQuestions.Add(qqEntity);
        quiz.TotalPoints = Math.Round(quiz.QuizQuestions.Sum(x => x.PointsOverride ?? x.Question.Points), 2);

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> UpdateQuizQuestionAsync(QuizQuestionUpdateDto dto, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
            .Include(q => q.Attempts)
            .FirstOrDefaultAsync(q => q.Id == dto.QuizId, ct);

        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct))
            return ServiceResult.Forbidden();

        if (quiz.Status != QuizStatus.Draft || quiz.Attempts.Count > 0)
            return ServiceResult.Validation("Cannot modify quiz questions after publishing or once attempts exist (BR-18).");

        var item = quiz.QuizQuestions.FirstOrDefault(qq => qq.Id == dto.QuizQuestionId);
        if (item == null)
            return ServiceResult.NotFound("Quiz question entry not found.");

        if (dto.Order < 1)
            return ServiceResult.Validation("Order must be at least 1.");

        if (dto.PointsOverride.HasValue && dto.PointsOverride.Value <= 0m)
            return ServiceResult.Validation("Points override must be greater than zero.");

        item.Order = dto.Order;
        item.PointsOverride = dto.PointsOverride.HasValue ? Math.Round(dto.PointsOverride.Value, 2) : null;
        quiz.TotalPoints = Math.Round(quiz.QuizQuestions.Sum(x => x.PointsOverride ?? x.Question.Points), 2);

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RemoveQuestionAsync(int quizId, int quizQuestionId, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
            .Include(q => q.Attempts)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);

        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct))
            return ServiceResult.Forbidden();

        if (quiz.Status != QuizStatus.Draft || quiz.Attempts.Count > 0)
            return ServiceResult.Validation("Cannot remove questions after publishing or once attempts exist (BR-18).");

        var item = quiz.QuizQuestions.FirstOrDefault(qq => qq.Id == quizQuestionId);
        if (item == null)
            return ServiceResult.NotFound("Quiz question entry not found.");

        quiz.QuizQuestions.Remove(item);
        _db.QuizQuestions.Remove(item);

        var ordered = quiz.QuizQuestions.OrderBy(x => x.Order).ToList();
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].Order = i + 1;
        }

        quiz.TotalPoints = Math.Round(ordered.Sum(x => x.PointsOverride ?? x.Question.Points), 2);
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> PublishAsync(int quizId, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);

        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct))
            return ServiceResult.Forbidden();

        if (quiz.Status != QuizStatus.Draft)
            return ServiceResult.Validation("Only Draft quizzes can be published.");

        if (quiz.QuizQuestions.Count == 0)
            return ServiceResult.Validation("Cannot publish an empty quiz. Add at least one question first.");

        if (quiz.EndAt <= quiz.StartAt)
            return ServiceResult.Validation("Quiz end time must be after start time.");

        quiz.TotalPoints = Math.Round(quiz.QuizQuestions.Sum(qq => qq.PointsOverride ?? qq.Question.Points), 2);
        quiz.Status = QuizStatus.Published;

        // Part 4.9: Notify active enrolled students
        var studentUserIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == quiz.GroupId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.Student.UserId)
            .Where(uid => !string.IsNullOrEmpty(uid))
            .Distinct()
            .ToListAsync(ct);

        foreach (var uid in studentUserIds)
        {
            _notifications.StageInApp(
                uid,
                $"اختبار جديد / New Quiz Published: {quiz.Title}",
                $"تم نشر اختبار '{quiz.Title}' (المدة {quiz.DurationMinutes} دقيقة).",
                NotificationType.Quiz,
                $"/Quizzes/Details/{quiz.Id}");
        }

        // TODO(T3.1): send quiz published email via IEmailSender

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> CloseAsync(int quizId, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var quiz = await _db.Quizzes.FirstOrDefaultAsync(q => q.Id == quizId, ct);
        if (quiz == null)
            return ServiceResult.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessGroupAsync(quiz.GroupId, ct))
            return ServiceResult.Forbidden();

        if (quiz.Status != QuizStatus.Published)
            return ServiceResult.Validation("Only Published quizzes can be closed.");

        quiz.Status = QuizStatus.Closed;
        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<StartAttemptOutcomeDto>> StartOrResumeAttemptAsync(int quizId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<StartAttemptOutcomeDto>.Forbidden("Only students can take quizzes.");

        var studentId = _currentUser.StudentId.Value;

        var quiz = await _db.Quizzes
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
                    .ThenInclude(qu => qu.Options)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);

        if (quiz == null)
            return ServiceResult<StartAttemptOutcomeDto>.NotFound("Quiz not found.");

        // BR-04: Student must hold Active enrollment
        var enrolled = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == quiz.GroupId && e.StudentId == studentId && e.Status == EnrollmentStatus.Active, ct);
        if (!enrolled)
            return ServiceResult<StartAttemptOutcomeDto>.Forbidden("You are not actively enrolled in this quiz's group.");

        var existingAttempts = await _db.QuizAttempts
            .Include(a => a.Answers)
            .Where(a => a.QuizId == quizId && a.StudentId == studentId)
            .OrderByDescending(a => a.AttemptNumber)
            .ToListAsync(ct);

        var now = UtcNow;
        var inProgress = existingAttempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress);

        if (inProgress != null)
        {
            var deadlineUtc = ComputeAttemptDeadlineUtc(inProgress.StartedAt, quiz);
            if (now > deadlineUtc)
            {
                await FinalizeAndAutoGradeAsync(inProgress, quiz, isTimeout: true, now, ct);
                return ServiceResult<StartAttemptOutcomeDto>.Success(new StartAttemptOutcomeDto(inProgress.Id, IsAlreadyCompleted: true));
            }

            // BR-05: Page reload / revisit resumes active InProgress attempt
            return ServiceResult<StartAttemptOutcomeDto>.Success(new StartAttemptOutcomeDto(inProgress.Id, IsAlreadyCompleted: false));
        }

        // New attempt rules (BR-05)
        if (quiz.Status != QuizStatus.Published)
            return ServiceResult<StartAttemptOutcomeDto>.Validation("This quiz is not currently open.");

        if (now < quiz.StartAt)
            return ServiceResult<StartAttemptOutcomeDto>.Validation("This quiz has not started yet.");

        if (now > quiz.EndAt)
            return ServiceResult<StartAttemptOutcomeDto>.Validation("The availability window for this quiz has closed.");

        if (existingAttempts.Count >= quiz.MaxAttempts)
            return ServiceResult<StartAttemptOutcomeDto>.Validation($"Maximum attempts ({quiz.MaxAttempts}) reached for this quiz.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var attempt = new QuizAttempt
        {
            QuizId = quiz.Id,
            StudentId = studentId,
            StartedAt = now,
            Status = AttemptStatus.InProgress,
            AttemptNumber = existingAttempts.Count + 1
        };

        _db.QuizAttempts.Add(attempt);
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<StartAttemptOutcomeDto>.Success(new StartAttemptOutcomeDto(attempt.Id, IsAlreadyCompleted: false));
    }

    public async Task<ServiceResult<QuizTakeDto>> GetAttemptTakeViewAsync(int attemptId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<QuizTakeDto>.Forbidden();

        var attempt = await _db.QuizAttempts
            .Include(a => a.Answers)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.Group)
                    .ThenInclude(g => g.Course)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Topic)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Options)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct);

        if (attempt == null)
            return ServiceResult<QuizTakeDto>.NotFound("Attempt not found.");

        if (attempt.StudentId != _currentUser.StudentId.Value)
            return ServiceResult<QuizTakeDto>.Forbidden();

        var quiz = attempt.Quiz;
        var deadlineUtc = ComputeAttemptDeadlineUtc(attempt.StartedAt, quiz);
        var now = UtcNow;

        if (attempt.Status != AttemptStatus.InProgress)
        {
            return ServiceResult<QuizTakeDto>.Success(new QuizTakeDto
            {
                AttemptId = attempt.Id,
                QuizId = quiz.Id,
                QuizTitle = quiz.Title,
                IsCompleted = true,
                Status = attempt.Status,
                RemainingSeconds = 0
            });
        }

        if (now > deadlineUtc)
        {
            await FinalizeAndAutoGradeAsync(attempt, quiz, isTimeout: true, now, ct);
            return ServiceResult<QuizTakeDto>.Success(new QuizTakeDto
            {
                AttemptId = attempt.Id,
                QuizId = quiz.Id,
                QuizTitle = quiz.Title,
                IsCompleted = true,
                Status = attempt.Status,
                RemainingSeconds = 0
            });
        }

        var remainingSeconds = Math.Max(0, (int)Math.Ceiling((deadlineUtc - now).TotalSeconds));
        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        var orderedQuestions = quiz.QuizQuestions.OrderBy(qq => qq.Order).ToList();
        if (quiz.ShuffleQuestions && orderedQuestions.Count > 1)
        {
            DeterministicShuffle(orderedQuestions, HashCode.Combine(attempt.Id, quiz.Id));
        }

        var takeQuestions = new List<QuizTakeQuestionDto>(orderedQuestions.Count);
        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            var qq = orderedQuestions[i];
            var q = qq.Question;
            answersByQuestion.TryGetValue(q.Id, out var savedAnswer);

            var options = q.Options
                .OrderBy(o => o.Order)
                .Select(o => new QuizTakeOptionDto(o.Id, o.Text, o.Order))
                .ToList();

            if (quiz.ShuffleOptions && options.Count > 1)
            {
                DeterministicShuffle(options, HashCode.Combine(attempt.Id, q.Id));
            }

            takeQuestions.Add(new QuizTakeQuestionDto
            {
                QuestionId = q.Id,
                Order = i + 1,
                Type = q.Type,
                TopicName = q.Topic.Name,
                Text = q.Text,
                Points = qq.PointsOverride ?? q.Points,
                SelectedOptionId = savedAnswer?.SelectedOptionId,
                TextAnswer = savedAnswer?.TextAnswer,
                Options = options
            });
        }

        return ServiceResult<QuizTakeDto>.Success(new QuizTakeDto
        {
            AttemptId = attempt.Id,
            QuizId = quiz.Id,
            QuizTitle = quiz.Title,
            GroupName = quiz.Group.Name,
            CourseName = quiz.Group.Course.Name,
            AttemptNumber = attempt.AttemptNumber,
            MaxAttempts = quiz.MaxAttempts,
            DurationMinutes = quiz.DurationMinutes,
            TotalPoints = quiz.TotalPoints,
            StartedAtUtc = attempt.StartedAt,
            DeadlineUtc = deadlineUtc,
            RemainingSeconds = remainingSeconds,
            IsCompleted = false,
            Status = attempt.Status,
            RowVersionBase64 = Convert.ToBase64String(attempt.RowVersion),
            Questions = takeQuestions
        });
    }

    public async Task<ServiceResult<AttemptAutosaveResultDto>> AutosaveAnswerAsync(AttemptAutosaveDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<AttemptAutosaveResultDto>.Forbidden();

        var attempt = await _db.QuizAttempts
            .Include(a => a.Answers)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Options)
            .FirstOrDefaultAsync(a => a.Id == dto.AttemptId, ct);

        if (attempt == null)
            return ServiceResult<AttemptAutosaveResultDto>.NotFound("Attempt not found.");

        if (attempt.StudentId != _currentUser.StudentId.Value)
            return ServiceResult<AttemptAutosaveResultDto>.Forbidden();

        var resultUrl = $"/Quizzes/Result/{attempt.Id}";

        if (attempt.Status != AttemptStatus.InProgress)
        {
            return ServiceResult<AttemptAutosaveResultDto>.Success(new AttemptAutosaveResultDto(
                Saved: false,
                Expired: false,
                AlreadySubmitted: true,
                RemainingSeconds: 0,
                SavedAtUtc: null,
                RedirectUrl: resultUrl,
                Message: "This attempt has already been submitted."));
        }

        var quiz = attempt.Quiz;
        var now = UtcNow;
        var deadlineUtc = ComputeAttemptDeadlineUtc(attempt.StartedAt, quiz);

        // BR-05: Reject late saves past deadline and auto-submit immediately
        if (now > deadlineUtc)
        {
            await FinalizeAndAutoGradeAsync(attempt, quiz, isTimeout: true, now, ct);
            return ServiceResult<AttemptAutosaveResultDto>.Success(new AttemptAutosaveResultDto(
                Saved: false,
                Expired: true,
                AlreadySubmitted: true,
                RemainingSeconds: 0,
                SavedAtUtc: null,
                RedirectUrl: resultUrl,
                Message: "Time expired; attempt was auto-submitted."));
        }

        var qq = quiz.QuizQuestions.FirstOrDefault(x => x.QuestionId == dto.QuestionId);
        if (qq == null)
            return ServiceResult<AttemptAutosaveResultDto>.Validation("Question does not belong to this quiz.");

        if (qq.Question.Type != QuestionType.Written && dto.SelectedOptionId.HasValue)
        {
            var validOption = qq.Question.Options.Any(o => o.Id == dto.SelectedOptionId.Value);
            if (!validOption)
                return ServiceResult<AttemptAutosaveResultDto>.Validation("Selected option does not belong to this question.");
        }

        var answer = attempt.Answers.FirstOrDefault(a => a.QuestionId == dto.QuestionId);
        if (answer == null)
        {
            answer = new AttemptAnswer
            {
                AttemptId = attempt.Id,
                QuestionId = dto.QuestionId
            };
            attempt.Answers.Add(answer);
        }

        if (qq.Question.Type == QuestionType.Written)
        {
            answer.SelectedOptionId = null;
            answer.TextAnswer = string.IsNullOrWhiteSpace(dto.TextAnswer) ? null : dto.TextAnswer.Trim();
        }
        else
        {
            answer.SelectedOptionId = dto.SelectedOptionId;
            answer.TextAnswer = null;
        }

        await _db.SaveChangesAsync(ct);

        var remaining = Math.Max(0, (int)Math.Ceiling((deadlineUtc - now).TotalSeconds));
        return ServiceResult<AttemptAutosaveResultDto>.Success(new AttemptAutosaveResultDto(
            Saved: true,
            Expired: false,
            AlreadySubmitted: false,
            RemainingSeconds: remaining,
            SavedAtUtc: now,
            RedirectUrl: null,
            Message: "Saved"));
    }

    public async Task<ServiceResult<AttemptResultDto>> SubmitAttemptAsync(AttemptSubmitDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.IsInRole(nameof(RoleName.Student)) || !_currentUser.StudentId.HasValue)
            return ServiceResult<AttemptResultDto>.Forbidden();

        var attempt = await _db.QuizAttempts
            .Include(a => a.Answers)
            .Include(a => a.Student)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Options)
            .FirstOrDefaultAsync(a => a.Id == dto.AttemptId, ct);

        if (attempt == null)
            return ServiceResult<AttemptResultDto>.NotFound("Attempt not found.");

        if (attempt.StudentId != _currentUser.StudentId.Value)
            return ServiceResult<AttemptResultDto>.Forbidden();

        // BR-05: Double-submit / concurrent tab idempotency
        if (attempt.Status != AttemptStatus.InProgress)
            return await GetAttemptResultAsync(attempt.Id, ct);

        // BR-10: Optimistic concurrency token check
        if (attempt.RowVersion.Length > 0 && !string.IsNullOrWhiteSpace(dto.RowVersionBase64))
        {
            byte[] providedBytes;
            try
            {
                providedBytes = Convert.FromBase64String(dto.RowVersionBase64);
            }
            catch (FormatException)
            {
                return ServiceResult<AttemptResultDto>.Validation("Invalid concurrency token.");
            }

            if (!providedBytes.SequenceEqual(attempt.RowVersion))
                return ServiceResult<AttemptResultDto>.Conflict();

            _db.Entry(attempt).Property(a => a.RowVersion).OriginalValue = providedBytes;
        }

        var now = UtcNow;
        var outcome = await FinalizeAndAutoGradeAsync(attempt, attempt.Quiz, dto.IsTimeout, now, ct);
        if (!outcome.Succeeded)
            return ServiceResult<AttemptResultDto>.Fail(outcome.FailureKind, outcome.ErrorMessage ?? "Submit conflict.");

        return await GetAttemptResultAsync(attempt.Id, ct);
    }

    public async Task<ServiceResult<AttemptResultDto>> GetAttemptForGradingAsync(int attemptId, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult<AttemptResultDto>.Forbidden();

        var attemptQuizId = await _db.QuizAttempts.AsNoTracking()
            .Where(a => a.Id == attemptId)
            .Select(a => (int?)a.QuizId)
            .FirstOrDefaultAsync(ct);

        if (!attemptQuizId.HasValue)
            return ServiceResult<AttemptResultDto>.NotFound("Attempt not found.");

        if (!await _ownership.CanAccessQuizAsync(attemptQuizId.Value, ct))
            return ServiceResult<AttemptResultDto>.Forbidden();

        return await GetAttemptResultAsync(attemptId, ct);
    }

    public async Task<ServiceResult> GradeWrittenAnswersAsync(ManualQuizGradeDto dto, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult.Forbidden();

        var attempt = await _db.QuizAttempts
            .Include(a => a.Student)
            .Include(a => a.Answers)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
            .FirstOrDefaultAsync(a => a.Id == dto.AttemptId, ct);

        if (attempt == null)
            return ServiceResult.NotFound("Attempt not found.");

        if (!await _ownership.CanAccessQuizAsync(attempt.QuizId, ct))
            return ServiceResult.Forbidden();

        if (attempt.Status == AttemptStatus.InProgress)
            return ServiceResult.Validation("Cannot manually grade an attempt that is still in progress.");

        // BR-10: Optimistic concurrency check
        if (attempt.RowVersion.Length > 0)
        {
            if (string.IsNullOrWhiteSpace(dto.RowVersionBase64))
                return ServiceResult.Conflict("Concurrency token is missing. Please reload the page.");

            byte[] providedBytes;
            try
            {
                providedBytes = Convert.FromBase64String(dto.RowVersionBase64);
            }
            catch (FormatException)
            {
                return ServiceResult.Validation("Invalid concurrency token.");
            }

            if (!providedBytes.SequenceEqual(attempt.RowVersion))
                return ServiceResult.Conflict();

            _db.Entry(attempt).Property(a => a.RowVersion).OriginalValue = providedBytes;
        }

        var qqByQuestionId = attempt.Quiz.QuizQuestions.ToDictionary(qq => qq.QuestionId);
        var answersById = attempt.Answers.ToDictionary(a => a.Id);

        foreach (var item in dto.Items)
        {
            if (!answersById.TryGetValue(item.AnswerId, out var answer))
                return ServiceResult.Validation("Invalid answer reference.");

            if (!qqByQuestionId.TryGetValue(answer.QuestionId, out var qq) || qq.Question.Type != QuestionType.Written)
                return ServiceResult.Validation("Only written answers can be manually graded here.");

            var maxPts = qq.PointsOverride ?? qq.Question.Points;
            if (item.AwardedPoints < 0m || item.AwardedPoints > maxPts)
                return ServiceResult.Validation($"Awarded points must be between 0 and {maxPts:N2}.");
        }

        var oldScore = attempt.TotalScore;
        var oldStatus = attempt.Status;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        foreach (var item in dto.Items)
        {
            var answer = answersById[item.AnswerId];
            var awarded = Math.Round(item.AwardedPoints, 2);
            answer.AwardedPoints = awarded;
            answer.IsCorrect = awarded > 0m;
            answer.Feedback = string.IsNullOrWhiteSpace(item.Feedback) ? null : item.Feedback.Trim();
        }

        var writtenQuestionIds = attempt.Quiz.QuizQuestions
            .Where(qq => qq.Question.Type == QuestionType.Written)
            .Select(qq => qq.QuestionId)
            .ToHashSet();

        var allWrittenGraded = writtenQuestionIds.All(qId =>
            attempt.Answers.Any(a => a.QuestionId == qId && a.AwardedPoints.HasValue));

        var totalScore = Math.Round(attempt.Answers.Sum(a => a.AwardedPoints ?? 0m), 2);
        attempt.TotalScore = totalScore;

        if (allWrittenGraded)
        {
            attempt.Status = AttemptStatus.Graded;
            await StageQuizGradedNotificationsAsync(attempt, ct);
        }

        // BR-16: Audit manual quiz grading
        _audit.Stage(
            oldStatus == AttemptStatus.Graded ? "QuizAttemptRegraded" : "QuizAttemptGraded",
            nameof(QuizAttempt),
            attempt.Id.ToString(),
            new { TotalScore = oldScore, Status = oldStatus.ToString() },
            new { TotalScore = totalScore, Status = attempt.Status.ToString() });

        try
        {
            await _db.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Conflict();
        }

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<AttemptResultDto>> GetAttemptResultAsync(int attemptId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<AttemptResultDto>.Forbidden();

        var attempt = await _db.QuizAttempts.AsNoTracking()
            .Include(a => a.Student)
            .Include(a => a.Answers)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.Group)
                    .ThenInclude(g => g.Course)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Topic)
            .Include(a => a.Quiz)
                .ThenInclude(q => q.QuizQuestions)
                    .ThenInclude(qq => qq.Question)
                        .ThenInclude(qu => qu.Options)
            .FirstOrDefaultAsync(a => a.Id == attemptId, ct);

        if (attempt == null)
            return ServiceResult<AttemptResultDto>.NotFound("Attempt not found.");

        if (!await CanAccessAttemptAsync(attempt.StudentId, attempt.Quiz.Group.TeacherId, ct))
            return ServiceResult<AttemptResultDto>.Forbidden();

        var isStaff = CanManageQuizzes();
        var canReviewAnswers = isStaff || attempt.Status == AttemptStatus.Graded;
        var answersByQuestion = attempt.Answers.ToDictionary(a => a.QuestionId);

        var answerRows = new List<AttemptAnswerReviewDto>();
        var pendingWritten = 0;

        foreach (var qq in attempt.Quiz.QuizQuestions.OrderBy(x => x.Order))
        {
            var q = qq.Question;
            var maxPts = qq.PointsOverride ?? q.Points;
            answersByQuestion.TryGetValue(q.Id, out var ans);

            var options = q.Options
                .OrderBy(o => o.Order)
                .Select(o => new QuestionOptionDto(o.Id, o.Text, canReviewAnswers && o.IsCorrect, o.Order))
                .ToList();

            var selectedOption = ans?.SelectedOptionId.HasValue == true
                ? q.Options.FirstOrDefault(o => o.Id == ans.SelectedOptionId.Value)
                : null;
            var correctOption = canReviewAnswers ? q.Options.FirstOrDefault(o => o.IsCorrect) : null;

            var isPendingManual = q.Type == QuestionType.Written && ans?.AwardedPoints == null;
            if (isPendingManual) pendingWritten++;

            answerRows.Add(new AttemptAnswerReviewDto(
                ans?.Id ?? 0,
                q.Id,
                qq.Order,
                q.Type,
                q.Topic.Name,
                q.Text,
                maxPts,
                ans?.SelectedOptionId,
                selectedOption?.Text,
                correctOption?.Id,
                correctOption?.Text,
                ans?.TextAnswer,
                ans?.IsCorrect,
                ans?.AwardedPoints,
                ans?.Feedback,
                isPendingManual,
                options));
        }

        var totalPoints = attempt.Quiz.TotalPoints > 0m
            ? attempt.Quiz.TotalPoints
            : answerRows.Sum(r => r.MaxPoints);

        decimal? pct = attempt.TotalScore.HasValue && totalPoints > 0m
            ? Math.Round(attempt.TotalScore.Value / totalPoints * 100m, 1)
            : null;

        return ServiceResult<AttemptResultDto>.Success(new AttemptResultDto
        {
            AttemptId = attempt.Id,
            QuizId = attempt.QuizId,
            QuizTitle = attempt.Quiz.Title,
            GroupId = attempt.Quiz.GroupId,
            GroupName = attempt.Quiz.Group.Name,
            CourseName = attempt.Quiz.Group.Course.Name,
            StudentId = attempt.StudentId,
            StudentName = attempt.Student.FullName,
            StudentCode = attempt.Student.StudentCode,
            AttemptNumber = attempt.AttemptNumber,
            Status = attempt.Status,
            StartedAtUtc = attempt.StartedAt,
            SubmittedAtUtc = attempt.SubmittedAt,
            TotalScore = attempt.TotalScore,
            TotalPoints = totalPoints,
            Percentage = pct,
            PendingWrittenCount = pendingWritten,
            CanReviewAnswers = canReviewAnswers,
            RowVersionBase64 = Convert.ToBase64String(attempt.RowVersion),
            Answers = answerRows
        });
    }

    public async Task<ServiceResult<QuizAnalyticsDto>> GetAnalyticsAsync(int quizId, CancellationToken ct = default)
    {
        if (!CanManageQuizzes())
            return ServiceResult<QuizAnalyticsDto>.Forbidden();

        var quiz = await _db.Quizzes.AsNoTracking()
            .Include(q => q.Group)
                .ThenInclude(g => g.Course)
            .Include(q => q.QuizQuestions)
                .ThenInclude(qq => qq.Question)
                    .ThenInclude(qu => qu.Topic)
            .Include(q => q.Attempts)
                .ThenInclude(a => a.Answers)
            .FirstOrDefaultAsync(q => q.Id == quizId, ct);

        if (quiz == null)
            return ServiceResult<QuizAnalyticsDto>.NotFound("Quiz not found.");

        if (!await _ownership.CanAccessQuizAsync(quizId, ct))
            return ServiceResult<QuizAnalyticsDto>.Forbidden();

        var totalPoints = quiz.TotalPoints > 0m
            ? quiz.TotalPoints
            : quiz.QuizQuestions.Sum(qq => qq.PointsOverride ?? qq.Question.Points);

        var submitted = quiz.Attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();
        var graded = submitted.Where(a => a.Status == AttemptStatus.Graded && a.TotalScore.HasValue).ToList();

        var avgScore = graded.Count > 0 ? Math.Round(graded.Average(a => a.TotalScore!.Value), 2) : 0m;
        var minScore = graded.Count > 0 ? graded.Min(a => a.TotalScore!.Value) : 0m;
        var maxScore = graded.Count > 0 ? graded.Max(a => a.TotalScore!.Value) : 0m;
        var avgPct = graded.Count > 0 && totalPoints > 0m ? Math.Round(avgScore / totalPoints * 100m, 1) : 0m;

        var buckets = new (string Label, decimal MinPct, decimal MaxPct)[]
        {
            ("< 50%", 0m, 49.99m),
            ("50% - 64%", 50m, 64.99m),
            ("65% - 74%", 65m, 74.99m),
            ("75% - 84%", 75m, 84.99m),
            ("85% - 100%", 85m, 100.01m)
        };

        var gradedPcts = graded
            .Select(a => totalPoints > 0m ? (a.TotalScore!.Value / totalPoints) * 100m : 0m)
            .ToList();

        var distribution = buckets.Select(b =>
        {
            var count = gradedPcts.Count(p => p >= b.MinPct && p <= b.MaxPct);
            var pct = gradedPcts.Count > 0 ? Math.Round(count / (decimal)gradedPcts.Count * 100m, 1) : 0m;
            return new GradeDistributionBucketDto(b.Label, count, pct);
        }).ToList();

        var allAnswers = submitted.SelectMany(a => a.Answers).ToList();
        var hardest = quiz.QuizQuestions
            .Select(qq =>
            {
                var maxPts = qq.PointsOverride ?? qq.Question.Points;
                var qAnswers = allAnswers.Where(a => a.QuestionId == qq.QuestionId && a.AwardedPoints.HasValue).ToList();
                var totalAns = qAnswers.Count;
                var incorrect = qAnswers.Count(a => a.IsCorrect == false || a.AwardedPoints < maxPts);
                var errRate = totalAns > 0 ? Math.Round(incorrect / (decimal)totalAns * 100m, 1) : 0m;
                var avgPts = totalAns > 0 ? Math.Round(qAnswers.Average(a => a.AwardedPoints!.Value), 2) : 0m;
                return new HardestQuestionDto(
                    qq.QuestionId,
                    qq.Question.Topic.Name,
                    qq.Question.Text,
                    qq.Question.Type,
                    totalAns,
                    incorrect,
                    errRate,
                    avgPts,
                    maxPts);
            })
            .OrderByDescending(h => h.ErrorRatePercent)
            .ThenBy(h => h.AveragePoints)
            .ToList();

        return ServiceResult<QuizAnalyticsDto>.Success(new QuizAnalyticsDto
        {
            QuizId = quiz.Id,
            QuizTitle = quiz.Title,
            GroupName = quiz.Group.Name,
            CourseName = quiz.Group.Course.Name,
            TotalPoints = totalPoints,
            TotalSubmittedAttempts = submitted.Count,
            GradedAttempts = graded.Count,
            PendingManualAttempts = submitted.Count - graded.Count,
            UniqueStudents = submitted.Select(a => a.StudentId).Distinct().Count(),
            AverageScore = avgScore,
            AveragePercentage = avgPct,
            MinScore = minScore,
            MaxScore = maxScore,
            Distribution = distribution,
            HardestQuestions = hardest
        });
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!CanManageQuizzes()) return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }

        return await query.OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(g => g.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(g => g.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(g => g.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active
                && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }

        return await query.OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    private async Task<ServiceResult> FinalizeAndAutoGradeAsync(
        QuizAttempt attempt,
        Quiz quiz,
        bool isTimeout,
        DateTime utcNow,
        CancellationToken ct)
    {
        var deadlineUtc = ComputeAttemptDeadlineUtc(attempt.StartedAt, quiz);
        var timedOut = isTimeout || utcNow > deadlineUtc;

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        attempt.SubmittedAt = utcNow;
        attempt.Status = timedOut ? AttemptStatus.AutoSubmitted : AttemptStatus.Submitted;

        var existingByQ = attempt.Answers.ToDictionary(a => a.QuestionId);
        var hasWritten = false;
        decimal totalScore = 0m;

        foreach (var qq in quiz.QuizQuestions)
        {
            var q = qq.Question;
            var maxPts = qq.PointsOverride ?? q.Points;

            if (!existingByQ.TryGetValue(q.Id, out var ans))
            {
                ans = new AttemptAnswer
                {
                    AttemptId = attempt.Id,
                    QuestionId = q.Id
                };
                attempt.Answers.Add(ans);
            }

            if (q.Type == QuestionType.Written)
            {
                hasWritten = true;
                ans.IsCorrect = null;
                ans.AwardedPoints = null;
                continue;
            }

            // BR-06: Objective auto-grading (MCQ & TrueFalse)
            var correctOptionId = q.Options.FirstOrDefault(o => o.IsCorrect)?.Id;
            var isCorrect = correctOptionId.HasValue && ans.SelectedOptionId == correctOptionId.Value;
            ans.IsCorrect = isCorrect;
            ans.AwardedPoints = isCorrect ? Math.Round(maxPts, 2) : 0m;
            totalScore += ans.AwardedPoints.Value;
        }

        attempt.TotalScore = Math.Round(totalScore, 2);

        if (!hasWritten)
        {
            attempt.Status = AttemptStatus.Graded;
            await StageQuizGradedNotificationsAsync(attempt, ct);
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);
            return ServiceResult.Success();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ServiceResult.Conflict();
        }
    }

    private async Task StageQuizGradedNotificationsAsync(QuizAttempt attempt, CancellationToken ct)
    {
        var totalPts = attempt.Quiz.TotalPoints;
        var scoreText = attempt.TotalScore.HasValue ? $"{attempt.TotalScore.Value:N2} / {totalPts:N2}" : "-";

        var studentUserId = attempt.Student?.UserId;
        if (string.IsNullOrWhiteSpace(studentUserId))
        {
            studentUserId = await _db.Students.AsNoTracking()
                .Where(s => s.Id == attempt.StudentId)
                .Select(s => s.UserId)
                .FirstOrDefaultAsync(ct);
        }

        if (!string.IsNullOrWhiteSpace(studentUserId))
        {
            _notifications.StageInApp(
                studentUserId,
                $"نتيجة الاختبار / Quiz Graded: {attempt.Quiz.Title}",
                $"درجتك في '{attempt.Quiz.Title}': {scoreText}.",
                NotificationType.Quiz,
                $"/Quizzes/Result/{attempt.Id}");
        }

        var parentUserIds = await _db.ParentStudents.AsNoTracking()
            .Where(ps => ps.StudentId == attempt.StudentId)
            .Select(ps => ps.Parent.UserId)
            .Where(uid => !string.IsNullOrEmpty(uid))
            .Distinct()
            .ToListAsync(ct);

        foreach (var parentUid in parentUserIds)
        {
            _notifications.StageInApp(
                parentUid,
                $"درجة اختبار / Quiz Result: {attempt.Quiz.Title}",
                $"تم اعتماد نتيجة اختبار '{attempt.Quiz.Title}': {scoreText}.",
                NotificationType.Quiz,
                $"/Quizzes/Result/{attempt.Id}");
        }
    }

    private static DateTime ComputeAttemptDeadlineUtc(DateTime startedAtUtc, Quiz quiz)
    {
        var durationDeadline = startedAtUtc.AddMinutes(quiz.DurationMinutes);
        return durationDeadline <= quiz.EndAt ? durationDeadline : quiz.EndAt;
    }

    private static string? ValidateQuizForm(QuizFormDto dto, out DateTime startUtc, out DateTime endUtc)
    {
        startUtc = CairoTimeConverter.ToUtc(dto.StartAtCairo);
        endUtc = CairoTimeConverter.ToUtc(dto.EndAtCairo);

        if (string.IsNullOrWhiteSpace(dto.Title))
            return "Quiz title is required.";

        if (dto.DurationMinutes < 1 || dto.DurationMinutes > 300)
            return "Duration must be between 1 and 300 minutes.";

        if (dto.MaxAttempts < 1 || dto.MaxAttempts > 20)
            return "Max attempts must be between 1 and 20.";

        if (endUtc <= startUtc)
            return "Availability end time must be after start time.";

        return null;
    }

    private bool CanManageQuizzes() =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));

    private async Task<bool> CanAccessAttemptAsync(int studentId, int groupTeacherId, CancellationToken ct)
    {
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;
        if (_currentUser.IsInRole(nameof(RoleName.Teacher))) return _currentUser.TeacherId == groupTeacherId;
        if (_currentUser.IsInRole(nameof(RoleName.Student))) return _currentUser.StudentId == studentId;

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            return await _db.ParentStudents.AsNoTracking()
                .AnyAsync(ps => ps.ParentId == _currentUser.ParentId.Value && ps.StudentId == studentId, ct);
        }

        return false;
    }

    private static void DeterministicShuffle<T>(IList<T> list, int seed)
    {
        var rng = new Random(seed);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
