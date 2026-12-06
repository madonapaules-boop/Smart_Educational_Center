using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: AssignmentService with group-scoped visibility (BR-04),
//              Cairo/UTC deadline tracking + IsLate flag (D-17, D-18),
//              teacher grading with RowVersion concurrency (BR-10), AuditLog
//              (BR-16), student/parent notifications (Part 4.9), and authorized
//              private submission downloads (BR-15, BR-07).
// What is left:// TODO(T3.1): send assignment email notification via IEmailSender
// Depends on:  T2.1 (entities, IOwnershipService, IAuditService, INotificationService), T2.2 (groups)
// ═══════════════════════════════════════════════════════════════════════════
public class AssignmentService : IAssignmentService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;

    public AssignmentService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IAuditService audit,
        INotificationService notifications)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _audit = audit;
        _notifications = notifications;
    }

    public async Task<PagedResult<AssignmentListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return new PagedResult<AssignmentListItemDto>();

        var (page, size) = PagedResult<AssignmentListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Assignments.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(a => a.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(a => a.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(a => a.Group.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active
                && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }
        else if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return new PagedResult<AssignmentListItemDto>();
        }

        if (groupId.HasValue)
            query = query.Where(a => a.GroupId == groupId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a => a.Title.Contains(term) || (a.Description != null && a.Description.Contains(term)));
        }

        var totalCount = await query.CountAsync(ct);

        var pageRows = await query
            .OrderByDescending(a => a.DueDate)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(a => new
            {
                a.Id,
                a.GroupId,
                GroupName = a.Group.Name,
                CourseName = a.Group.Course.Name,
                a.Title,
                a.DueDate,
                a.MaxScore,
                a.AllowResubmission
            })
            .ToListAsync(ct);

        var assignmentIds = pageRows.Select(a => a.Id).ToList();

        var subStats = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => assignmentIds.Contains(s.AssignmentId) && s.Status != SubmissionStatus.NotSubmitted)
            .GroupBy(s => s.AssignmentId)
            .Select(g => new
            {
                AssignmentId = g.Key,
                Submitted = g.Count(),
                Graded = g.Count(x => x.Status == SubmissionStatus.Graded)
            })
            .ToDictionaryAsync(x => x.AssignmentId, ct);

        Dictionary<int, (SubmissionStatus Status, bool IsLate, decimal? Score, int SubmissionId)> mySubs = new();
        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            mySubs = await _db.AssignmentSubmissions.AsNoTracking()
                .Where(s => assignmentIds.Contains(s.AssignmentId) && s.StudentId == sid)
                .ToDictionaryAsync(s => s.AssignmentId, s => (s.Status, s.IsLate, s.Score, s.Id), ct);
        }

        var items = pageRows.Select(a =>
        {
            subStats.TryGetValue(a.Id, out var stat);
            var hasMySub = mySubs.TryGetValue(a.Id, out var mySub);
            return new AssignmentListItemDto(
                a.Id,
                a.GroupId,
                a.GroupName,
                a.CourseName,
                a.Title,
                a.DueDate,
                a.MaxScore,
                a.AllowResubmission,
                stat?.Submitted ?? 0,
                stat?.Graded ?? 0,
                hasMySub ? mySub.Status : (_currentUser.IsInRole(nameof(RoleName.Student)) ? SubmissionStatus.NotSubmitted : null),
                hasMySub ? mySub.IsLate : null,
                hasMySub ? mySub.Score : null,
                hasMySub ? mySub.SubmissionId : null);
        }).ToList();

        return new PagedResult<AssignmentListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        };
    }

    public async Task<ServiceResult<AssignmentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<AssignmentDetailDto>.Forbidden();

        var assignment = await _db.Assignments.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                a.Id,
                a.GroupId,
                GroupName = a.Group.Name,
                CourseName = a.Group.Course.Name,
                TeacherName = a.Group.Teacher.FullName,
                a.Title,
                a.Description,
                a.DueDate,
                a.MaxScore,
                a.AllowResubmission,
                a.CreatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (assignment == null)
            return ServiceResult<AssignmentDetailDto>.NotFound("Assignment not found.");

        if (!await _ownership.CanAccessGroupAsync(assignment.GroupId, ct))
            return ServiceResult<AssignmentDetailDto>.Forbidden();

        AssignmentSubmissionDto? mySubmission = null;
        IReadOnlyList<AssignmentSubmissionDto> submissions = Array.Empty<AssignmentSubmissionDto>();

        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            mySubmission = await _db.AssignmentSubmissions.AsNoTracking()
                .Where(s => s.AssignmentId == id && s.StudentId == sid)
                .Select(s => new AssignmentSubmissionDto
                {
                    Id = s.Id,
                    AssignmentId = s.AssignmentId,
                    StudentId = s.StudentId,
                    StudentName = s.Student.FullName,
                    StudentCode = s.Student.StudentCode,
                    TextAnswer = s.TextAnswer,
                    FilePath = s.FilePath,
                    SubmittedAtUtc = s.SubmittedAt,
                    IsLate = s.IsLate,
                    Status = s.Status,
                    Score = s.Score,
                    MaxScore = assignment.MaxScore,
                    Feedback = s.Feedback,
                    GradedAtUtc = s.GradedAt,
                    RowVersionBase64 = Convert.ToBase64String(s.RowVersion)
                })
                .FirstOrDefaultAsync(ct);
        }
        else if (CanManageAssignments())
        {
            var enrolled = await _db.Enrollments.AsNoTracking()
                .Where(e => e.GroupId == assignment.GroupId
                            && e.Status == EnrollmentStatus.Active
                            && !e.Student.IsDeleted)
                .OrderBy(e => e.Student.FullName)
                .Select(e => new { e.StudentId, e.Student.FullName, e.Student.StudentCode })
                .ToListAsync(ct);

            var existingSubs = await _db.AssignmentSubmissions.AsNoTracking()
                .Where(s => s.AssignmentId == id)
                .ToDictionaryAsync(s => s.StudentId, ct);

            var list = new List<AssignmentSubmissionDto>();
            foreach (var st in enrolled)
            {
                if (existingSubs.TryGetValue(st.StudentId, out var s))
                {
                    list.Add(new AssignmentSubmissionDto
                    {
                        Id = s.Id,
                        AssignmentId = id,
                        StudentId = st.StudentId,
                        StudentName = st.FullName,
                        StudentCode = st.StudentCode,
                        TextAnswer = s.TextAnswer,
                        FilePath = s.FilePath,
                        SubmittedAtUtc = s.SubmittedAt,
                        IsLate = s.IsLate,
                        Status = s.Status,
                        Score = s.Score,
                        MaxScore = assignment.MaxScore,
                        Feedback = s.Feedback,
                        GradedAtUtc = s.GradedAt,
                        RowVersionBase64 = Convert.ToBase64String(s.RowVersion)
                    });
                }
                else
                {
                    list.Add(new AssignmentSubmissionDto
                    {
                        Id = 0,
                        AssignmentId = id,
                        StudentId = st.StudentId,
                        StudentName = st.FullName,
                        StudentCode = st.StudentCode,
                        Status = SubmissionStatus.NotSubmitted,
                        MaxScore = assignment.MaxScore
                    });
                }
            }

            submissions = list;
        }

        return ServiceResult<AssignmentDetailDto>.Success(new AssignmentDetailDto
        {
            Id = assignment.Id,
            GroupId = assignment.GroupId,
            GroupName = assignment.GroupName,
            CourseName = assignment.CourseName,
            TeacherName = assignment.TeacherName,
            Title = assignment.Title,
            Description = assignment.Description,
            DueDateUtc = assignment.DueDate,
            MaxScore = assignment.MaxScore,
            AllowResubmission = assignment.AllowResubmission,
            CreatedAt = assignment.CreatedAt,
            MySubmission = mySubmission,
            Submissions = submissions
        });
    }

    public async Task<ServiceResult<int>> CreateAsync(AssignmentFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageAssignments())
            return ServiceResult<int>.Forbidden();

        var groupExists = await _db.Groups.AsNoTracking().AnyAsync(g => g.Id == dto.GroupId, ct);
        if (!groupExists)
            return ServiceResult<int>.NotFound("Group not found.");

        if (!await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Title))
            return ServiceResult<int>.Validation("Assignment title is required.");

        if (dto.MaxScore <= 0m)
            return ServiceResult<int>.Validation("MaxScore must be greater than zero.");

        var assignment = new Assignment
        {
            GroupId = dto.GroupId,
            Title = dto.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            DueDate = CairoTimeConverter.ToUtc(dto.DueDateCairo),
            MaxScore = Math.Round(dto.MaxScore, 2),
            AllowResubmission = dto.AllowResubmission
        };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        _db.Assignments.Add(assignment);
        await _db.SaveChangesAsync(ct);

        // Part 4.9: New assignment -> group's active enrolled students
        // TODO(T3.1): send SMTP assignment email via IEmailSender
        var studentUserIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == dto.GroupId
                        && e.Status == EnrollmentStatus.Active
                        && !e.Student.IsDeleted)
            .Select(e => e.Student.UserId)
            .Where(uid => !string.IsNullOrEmpty(uid))
            .Distinct()
            .ToListAsync(ct);

        foreach (var uid in studentUserIds)
        {
            _notifications.StageInApp(
                uid,
                $"واجب جديد / New Assignment: {assignment.Title}",
                $"تم نشر واجب جديد '{assignment.Title}'. آخر موعد للتسليم: {CairoTimeConverter.ToCairo(assignment.DueDate):yyyy-MM-dd HH:mm}.",
                NotificationType.Assignment,
                $"/Assignments/Details/{assignment.Id}");
        }

        if (studentUserIds.Count > 0)
            await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int>.Success(assignment.Id);
    }

    public async Task<ServiceResult> UpdateAsync(AssignmentFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageAssignments())
            return ServiceResult.Forbidden();

        var assignment = await _db.Assignments.FirstOrDefaultAsync(a => a.Id == dto.Id, ct);
        if (assignment == null)
            return ServiceResult.NotFound("Assignment not found.");

        if (!await _ownership.CanAccessGroupAsync(assignment.GroupId, ct)
            || !await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
        {
            return ServiceResult.Forbidden();
        }

        if (string.IsNullOrWhiteSpace(dto.Title))
            return ServiceResult.Validation("Assignment title is required.");

        if (dto.MaxScore <= 0m)
            return ServiceResult.Validation("MaxScore must be greater than zero.");

        assignment.GroupId = dto.GroupId;
        assignment.Title = dto.Title.Trim();
        assignment.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        assignment.DueDate = CairoTimeConverter.ToUtc(dto.DueDateCairo);
        assignment.MaxScore = Math.Round(dto.MaxScore, 2);
        assignment.AllowResubmission = dto.AllowResubmission;

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult<int>> SubmitAsync(AssignmentSubmitDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated
            || !_currentUser.IsInRole(nameof(RoleName.Student))
            || !_currentUser.StudentId.HasValue)
        {
            return ServiceResult<int>.Forbidden();
        }

        var studentId = _currentUser.StudentId.Value;

        var assignment = await _db.Assignments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == dto.AssignmentId, ct);

        if (assignment == null)
            return ServiceResult<int>.NotFound("Assignment not found.");

        // BR-04: Student must have Active enrollment in the assignment's group
        var isEnrolled = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == assignment.GroupId
                        && e.StudentId == studentId
                        && e.Status == EnrollmentStatus.Active, ct);

        if (!isEnrolled)
            return ServiceResult<int>.Forbidden("You are not actively enrolled in this assignment's group.");

        if (string.IsNullOrWhiteSpace(dto.TextAnswer) && string.IsNullOrWhiteSpace(dto.FilePath))
            return ServiceResult<int>.Validation("Please provide a text answer or attach a file.");

        var now = DateTime.UtcNow;
        var isLate = now > assignment.DueDate;

        var existing = await _db.AssignmentSubmissions
            .FirstOrDefaultAsync(s => s.AssignmentId == assignment.Id && s.StudentId == studentId, ct);

        if (existing != null)
        {
            if (existing.Status == SubmissionStatus.Graded)
                return ServiceResult<int>.Validation("This submission has already been graded.");

            if (existing.Status == SubmissionStatus.Submitted && !assignment.AllowResubmission)
                return ServiceResult<int>.Validation("Resubmission is not enabled for this assignment.");

            existing.TextAnswer = string.IsNullOrWhiteSpace(dto.TextAnswer) ? null : dto.TextAnswer.Trim();
            if (!string.IsNullOrWhiteSpace(dto.FilePath))
                existing.FilePath = dto.FilePath.Trim();
            existing.SubmittedAt = now;
            existing.IsLate = isLate;
            existing.Status = SubmissionStatus.Submitted;

            await _db.SaveChangesAsync(ct);
            return ServiceResult<int>.Success(existing.Id);
        }

        var submission = new AssignmentSubmission
        {
            AssignmentId = assignment.Id,
            StudentId = studentId,
            TextAnswer = string.IsNullOrWhiteSpace(dto.TextAnswer) ? null : dto.TextAnswer.Trim(),
            FilePath = string.IsNullOrWhiteSpace(dto.FilePath) ? null : dto.FilePath.Trim(),
            SubmittedAt = now,
            IsLate = isLate,
            Status = SubmissionStatus.Submitted
        };

        _db.AssignmentSubmissions.Add(submission);
        await _db.SaveChangesAsync(ct);
        return ServiceResult<int>.Success(submission.Id);
    }

    public async Task<ServiceResult<AssignmentSubmissionDto>> GetSubmissionForGradingAsync(int submissionId, CancellationToken ct = default)
    {
        if (!CanManageAssignments())
            return ServiceResult<AssignmentSubmissionDto>.Forbidden();

        var sub = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => new AssignmentSubmissionDto
            {
                Id = s.Id,
                AssignmentId = s.AssignmentId,
                StudentId = s.StudentId,
                StudentName = s.Student.FullName,
                StudentCode = s.Student.StudentCode,
                TextAnswer = s.TextAnswer,
                FilePath = s.FilePath,
                SubmittedAtUtc = s.SubmittedAt,
                IsLate = s.IsLate,
                Status = s.Status,
                Score = s.Score,
                MaxScore = s.Assignment.MaxScore,
                Feedback = s.Feedback,
                GradedAtUtc = s.GradedAt,
                RowVersionBase64 = Convert.ToBase64String(s.RowVersion)
            })
            .FirstOrDefaultAsync(ct);

        if (sub == null)
            return ServiceResult<AssignmentSubmissionDto>.NotFound("Submission not found.");

        if (!await _ownership.CanAccessSubmissionAsync(submissionId, ct))
            return ServiceResult<AssignmentSubmissionDto>.Forbidden();

        return ServiceResult<AssignmentSubmissionDto>.Success(sub);
    }

    public async Task<ServiceResult> GradeSubmissionAsync(AssignmentGradeDto dto, CancellationToken ct = default)
    {
        if (!CanManageAssignments())
            return ServiceResult.Forbidden();

        var submission = await _db.AssignmentSubmissions
            .Include(s => s.Assignment)
            .Include(s => s.Student)
            .FirstOrDefaultAsync(s => s.Id == dto.SubmissionId, ct);

        if (submission == null)
            return ServiceResult.NotFound("Submission not found.");

        if (!await _ownership.CanAccessSubmissionAsync(submission.Id, ct))
            return ServiceResult.Forbidden();

        if (submission.Status == SubmissionStatus.NotSubmitted)
            return ServiceResult.Validation("Cannot grade an unsubmitted entry.");

        if (dto.Score < 0m || dto.Score > submission.Assignment.MaxScore)
            return ServiceResult.Validation($"Score must be between 0 and {submission.Assignment.MaxScore:N2}.");

        // BR-10: Optimistic concurrency using RowVersion
        if (submission.RowVersion.Length > 0)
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

            if (!providedBytes.SequenceEqual(submission.RowVersion))
                return ServiceResult.Conflict();

            _db.Entry(submission).Property(s => s.RowVersion).OriginalValue = providedBytes;
        }

        var oldScore = submission.Score;
        var oldStatus = submission.Status;
        var oldFeedback = submission.Feedback;

        var newScore = Math.Round(dto.Score, 2);
        var newFeedback = string.IsNullOrWhiteSpace(dto.Feedback) ? null : dto.Feedback.Trim();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        submission.Score = newScore;
        submission.Feedback = newFeedback;
        submission.GradedBy = _currentUser.UserId;
        submission.GradedAt = DateTime.UtcNow;
        submission.Status = SubmissionStatus.Graded;

        // BR-16: Audit grade creation/changes
        _audit.Stage(
            oldStatus == SubmissionStatus.Graded ? "AssignmentSubmissionRegraded" : "AssignmentSubmissionGraded",
            nameof(AssignmentSubmission),
            submission.Id.ToString(),
            new { Score = oldScore, Status = oldStatus.ToString(), Feedback = oldFeedback },
            new { Score = newScore, Status = SubmissionStatus.Graded.ToString(), Feedback = newFeedback });

        // Part 4.9: Submission graded -> Student + linked Parent(s) (in-app)
        if (!string.IsNullOrWhiteSpace(submission.Student.UserId))
        {
            _notifications.StageInApp(
                submission.Student.UserId,
                $"تم تصحيح الواجب / Assignment Graded: {submission.Assignment.Title}",
                $"حصلت على {newScore:N2} / {submission.Assignment.MaxScore:N2} في '{submission.Assignment.Title}'.",
                NotificationType.SubmissionGraded,
                $"/Assignments/Details/{submission.AssignmentId}");
        }

        var parentUserIds = await _db.ParentStudents.AsNoTracking()
            .Where(ps => ps.StudentId == submission.StudentId)
            .Select(ps => ps.Parent.UserId)
            .Where(uid => !string.IsNullOrEmpty(uid))
            .Distinct()
            .ToListAsync(ct);

        foreach (var parentUid in parentUserIds)
        {
            _notifications.StageInApp(
                parentUid,
                $"درجة واجب / Graded Assignment: {submission.Student.FullName}",
                $"تم تصحيح واجب '{submission.Assignment.Title}' للطالب {submission.Student.FullName}: {newScore:N2} / {submission.Assignment.MaxScore:N2}.",
                NotificationType.SubmissionGraded,
                $"/Parent/Progress?studentId={submission.StudentId}");
        }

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

    public async Task<ServiceResult<StoredFileDownloadDto>> GetSubmissionFileForDownloadAsync(int submissionId, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<StoredFileDownloadDto>.Forbidden();

        var sub = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => new { s.Id, s.FilePath, s.Student.StudentCode, AssignmentTitle = s.Assignment.Title })
            .FirstOrDefaultAsync(ct);

        if (sub == null)
            return ServiceResult<StoredFileDownloadDto>.NotFound("Submission not found.");

        // BR-07, BR-15: strictly owning Student, linked Parent, owning Teacher, or Admin
        if (!await _ownership.CanAccessSubmissionAsync(submissionId, ct))
            return ServiceResult<StoredFileDownloadDto>.Forbidden();

        if (string.IsNullOrWhiteSpace(sub.FilePath))
            return ServiceResult<StoredFileDownloadDto>.NotFound("No file attached to this submission.");

        var ext = Path.GetExtension(sub.FilePath);
        var downloadName = $"{sub.StudentCode}-submission-{sub.Id}{ext}";
        return ServiceResult<StoredFileDownloadDto>.Success(new StoredFileDownloadDto(sub.FilePath, downloadName));
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!CanManageAssignments()) return Array.Empty<LookupOptionDto>();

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

        return await query.OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    private bool CanManageAssignments() =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));
}
