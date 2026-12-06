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
// What exists: GradebookService aggregating AssignmentSubmissions, QuizAttempts,
//              and manual Grade records per Group and per Student with strict
//              role & ownership scoping (BR-04, BR-07), RowVersion concurrency
//              (BR-10), AuditLog tracking (BR-16), and Part 4.9 notifications.
// Depends on:  T2.1 (entities, IOwnershipService, IAuditService, INotificationService),
//              T2.2 (groups, enrollments), T2.3 (assignments)
// Used by:     GradebookController (T2.4), T3.1 (Parent), T3.2 (Reports), T3.3 (Risk Score)
// ═══════════════════════════════════════════════════════════════════════════
public class GradebookService : IGradebookService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;

    public GradebookService(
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

    public async Task<ServiceResult<GroupGradebookDto>> GetGroupGradebookAsync(int groupId, CancellationToken ct = default)
    {
        if (!CanManageGradebook())
            return ServiceResult<GroupGradebookDto>.Forbidden();

        var group = await _db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new
            {
                g.Id,
                g.Name,
                CourseName = g.Course.Name,
                TeacherName = g.Teacher.FullName
            })
            .FirstOrDefaultAsync(ct);

        if (group == null)
            return ServiceResult<GroupGradebookDto>.NotFound("Group not found.");

        if (!await _ownership.CanAccessGroupAsync(groupId, ct))
            return ServiceResult<GroupGradebookDto>.Forbidden();

        var students = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == groupId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .Select(e => new { e.StudentId, e.Student.FullName, e.Student.StudentCode })
            .ToListAsync(ct);

        var assignments = await _db.Assignments.AsNoTracking()
            .Where(a => a.GroupId == groupId)
            .OrderBy(a => a.DueDate)
            .Select(a => new { a.Id, a.Title, a.MaxScore, a.DueDate })
            .ToListAsync(ct);

        var quizzes = await _db.Quizzes.AsNoTracking()
            .Where(q => q.GroupId == groupId && q.Status != QuizStatus.Draft)
            .OrderBy(q => q.StartAt)
            .Select(q => new { q.Id, q.Title, q.TotalPoints, q.StartAt })
            .ToListAsync(ct);

        var manualGrades = await _db.Grades.AsNoTracking()
            .Where(gr => gr.GroupId == groupId)
            .Include(gr => gr.Student)
            .OrderByDescending(gr => gr.CreatedAt)
            .ToListAsync(ct);

        var manualColumns = manualGrades
            .GroupBy(gr => new { gr.Title, gr.MaxScore })
            .Select(g => new GradebookColumnDto(
                $"M:{g.Key.Title}:{g.Key.MaxScore:0.##}",
                "Manual",
                g.First().Id,
                g.Key.Title,
                g.Key.MaxScore,
                g.Max(x => x.CreatedAt)))
            .ToList();

        var columns = new List<GradebookColumnDto>();
        columns.AddRange(assignments.Select(a => new GradebookColumnDto($"A:{a.Id}", "Assignment", a.Id, a.Title, a.MaxScore, a.DueDate)));
        columns.AddRange(quizzes.Select(q => new GradebookColumnDto($"Q:{q.Id}", "Quiz", q.Id, q.Title, q.TotalPoints, q.StartAt)));
        columns.AddRange(manualColumns);

        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var submissions = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => assignmentIds.Contains(s.AssignmentId))
            .Select(s => new { s.Id, s.AssignmentId, s.StudentId, s.Status, s.Score })
            .ToListAsync(ct);
        var subLookup = submissions.ToDictionary(s => (s.AssignmentId, s.StudentId));

        var quizIds = quizzes.Select(q => q.Id).ToList();
        var attempts = await _db.QuizAttempts.AsNoTracking()
            .Where(a => quizIds.Contains(a.QuizId) && a.Status != AttemptStatus.InProgress)
            .ToListAsync(ct);
        var bestAttemptLookup = attempts
            .GroupBy(a => (a.QuizId, a.StudentId))
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(a => a.TotalScore ?? -1m).ThenByDescending(a => a.AttemptNumber).First());

        var rows = new List<GradebookStudentRowDto>(students.Count);
        foreach (var st in students)
        {
            var cells = new Dictionary<string, GradebookCellDto>();
            decimal earned = 0m;
            decimal possible = 0m;

            foreach (var a in assignments)
            {
                var key = $"A:{a.Id}";
                subLookup.TryGetValue((a.Id, st.StudentId), out var sub);
                var score = sub?.Status == SubmissionStatus.Graded ? sub.Score : null;
                if (score.HasValue)
                {
                    earned += score.Value;
                    possible += a.MaxScore;
                }

                cells[key] = new GradebookCellDto(
                    key,
                    score,
                    a.MaxScore,
                    sub?.Status.ToString() ?? nameof(SubmissionStatus.NotSubmitted),
                    sub != null ? $"/Assignments/Grade?submissionId={sub.Id}" : $"/Assignments/Details/{a.Id}");
            }

            foreach (var q in quizzes)
            {
                var key = $"Q:{q.Id}";
                bestAttemptLookup.TryGetValue((q.Id, st.StudentId), out var att);
                var score = att?.Status == AttemptStatus.Graded ? att.TotalScore : null;
                if (score.HasValue)
                {
                    earned += score.Value;
                    possible += q.TotalPoints;
                }

                cells[key] = new GradebookCellDto(
                    key,
                    score,
                    q.TotalPoints,
                    att?.Status.ToString() ?? nameof(SubmissionStatus.NotSubmitted),
                    att != null ? $"/Quizzes/Result/{att.Id}" : $"/Quizzes/Details/{q.Id}");
            }

            foreach (var mc in manualColumns)
            {
                var gr = manualGrades.FirstOrDefault(x =>
                    x.StudentId == st.StudentId &&
                    x.Title == mc.Title &&
                    x.MaxScore == mc.MaxScore);

                if (gr != null)
                {
                    earned += gr.Score;
                    possible += gr.MaxScore;
                }

                cells[mc.Key] = new GradebookCellDto(
                    mc.Key,
                    gr?.Score,
                    mc.MaxScore,
                    gr != null ? nameof(SubmissionStatus.Graded) : "-",
                    gr != null ? $"/Gradebook/EditManual?id={gr.Id}" : null);
            }

            var pct = possible > 0m ? Math.Round(earned / possible * 100m, 1) : 0m;
            rows.Add(new GradebookStudentRowDto(st.StudentId, st.FullName, st.StudentCode, cells, Math.Round(earned, 2), Math.Round(possible, 2), pct));
        }

        var manualDtos = manualGrades.Select(gr => new ManualGradeItemDto(
            gr.Id,
            gr.StudentId,
            gr.Student.FullName,
            gr.Student.StudentCode,
            gr.GroupId,
            gr.Title,
            gr.Score,
            gr.MaxScore,
            gr.Notes,
            Convert.ToBase64String(gr.RowVersion),
            gr.CreatedAt)).ToList();

        return ServiceResult<GroupGradebookDto>.Success(new GroupGradebookDto
        {
            GroupId = group.Id,
            GroupName = group.Name,
            CourseName = group.CourseName,
            TeacherName = group.TeacherName,
            Columns = columns,
            Rows = rows,
            ManualGrades = manualDtos
        });
    }

    public async Task<ServiceResult<StudentGradebookDto>> GetStudentGradebookAsync(int? studentId = null, CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return ServiceResult<StudentGradebookDto>.Forbidden();

        var targetStudentId = studentId;
        if (_currentUser.IsInRole(nameof(RoleName.Student)))
        {
            if (!_currentUser.StudentId.HasValue)
                return ServiceResult<StudentGradebookDto>.Forbidden();

            if (targetStudentId.HasValue && targetStudentId.Value != _currentUser.StudentId.Value)
                return ServiceResult<StudentGradebookDto>.Forbidden();

            targetStudentId = _currentUser.StudentId.Value;
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)))
        {
            if (!_currentUser.ParentId.HasValue)
                return ServiceResult<StudentGradebookDto>.Forbidden();

            var linkedIds = await _db.ParentStudents.AsNoTracking()
                .Where(ps => ps.ParentId == _currentUser.ParentId.Value)
                .Select(ps => ps.StudentId)
                .ToListAsync(ct);

            if (linkedIds.Count == 0)
                return ServiceResult<StudentGradebookDto>.NotFound("No linked students found.");

            if (!targetStudentId.HasValue)
                targetStudentId = linkedIds[0];
            else if (!linkedIds.Contains(targetStudentId.Value))
                return ServiceResult<StudentGradebookDto>.Forbidden();
        }
        else if (!targetStudentId.HasValue)
        {
            return ServiceResult<StudentGradebookDto>.Validation("Please select a student.");
        }

        if (!await _ownership.CanAccessStudentAsync(targetStudentId.Value, ct))
            return ServiceResult<StudentGradebookDto>.Forbidden();

        var student = await _db.Students.AsNoTracking()
            .Where(s => s.Id == targetStudentId.Value && !s.IsDeleted)
            .Select(s => new { s.Id, s.FullName, s.StudentCode })
            .FirstOrDefaultAsync(ct);

        if (student == null)
            return ServiceResult<StudentGradebookDto>.NotFound("Student not found.");

        var enrollmentsQuery = _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Active);

        // BR-04: Teachers only see groups they teach
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            enrollmentsQuery = enrollmentsQuery.Where(e => e.Group.TeacherId == tid);
        }

        var groups = await enrollmentsQuery
            .OrderBy(e => e.Group.Name)
            .Select(e => new
            {
                e.GroupId,
                GroupName = e.Group.Name,
                CourseName = e.Group.Course.Name,
                TeacherName = e.Group.Teacher.FullName
            })
            .ToListAsync(ct);

        var groupIds = groups.Select(g => g.GroupId).ToList();

        var assignments = await _db.Assignments.AsNoTracking()
            .Where(a => groupIds.Contains(a.GroupId))
            .ToListAsync(ct);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var mySubs = await _db.AssignmentSubmissions.AsNoTracking()
            .Where(s => assignmentIds.Contains(s.AssignmentId) && s.StudentId == student.Id)
            .ToDictionaryAsync(s => s.AssignmentId, ct);

        var quizzes = await _db.Quizzes.AsNoTracking()
            .Where(q => groupIds.Contains(q.GroupId) && q.Status != QuizStatus.Draft)
            .ToListAsync(ct);
        var quizIds = quizzes.Select(q => q.Id).ToList();
        var myAttempts = await _db.QuizAttempts.AsNoTracking()
            .Where(a => quizIds.Contains(a.QuizId) && a.StudentId == student.Id && a.Status != AttemptStatus.InProgress)
            .ToListAsync(ct);
        var bestByQuiz = myAttempts
            .GroupBy(a => a.QuizId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.TotalScore ?? -1m).ThenByDescending(x => x.AttemptNumber).First());

        var manualGrades = await _db.Grades.AsNoTracking()
            .Where(gr => groupIds.Contains(gr.GroupId) && gr.StudentId == student.Id)
            .OrderByDescending(gr => gr.CreatedAt)
            .ToListAsync(ct);

        var sections = new List<StudentGradebookGroupSectionDto>();
        decimal overallEarned = 0m;
        decimal overallPossible = 0m;

        foreach (var grp in groups)
        {
            var entries = new List<StudentGradebookEntryDto>();

            foreach (var a in assignments.Where(x => x.GroupId == grp.GroupId))
            {
                mySubs.TryGetValue(a.Id, out var sub);
                var score = sub?.Status == SubmissionStatus.Graded ? sub.Score : null;
                entries.Add(new StudentGradebookEntryDto(
                    "Assignment",
                    a.Title,
                    score,
                    a.MaxScore,
                    sub?.Status.ToString() ?? nameof(SubmissionStatus.NotSubmitted),
                    sub?.GradedAt ?? a.DueDate,
                    sub?.Feedback,
                    $"/Assignments/Details/{a.Id}"));
            }

            foreach (var q in quizzes.Where(x => x.GroupId == grp.GroupId))
            {
                bestByQuiz.TryGetValue(q.Id, out var att);
                var score = att?.Status == AttemptStatus.Graded ? att.TotalScore : null;
                entries.Add(new StudentGradebookEntryDto(
                    q.Type.ToString(),
                    q.Title,
                    score,
                    q.TotalPoints,
                    att?.Status.ToString() ?? nameof(SubmissionStatus.NotSubmitted),
                    att?.SubmittedAt ?? q.StartAt,
                    null,
                    att != null ? $"/Quizzes/Result/{att.Id}" : $"/Quizzes/Details/{q.Id}"));
            }

            foreach (var mg in manualGrades.Where(x => x.GroupId == grp.GroupId))
            {
                entries.Add(new StudentGradebookEntryDto(
                    "Manual",
                    mg.Title,
                    mg.Score,
                    mg.MaxScore,
                    nameof(SubmissionStatus.Graded),
                    mg.CreatedAt,
                    mg.Notes,
                    null));
            }

            var earned = entries.Where(e => e.Score.HasValue).Sum(e => e.Score!.Value);
            var possible = entries.Where(e => e.Score.HasValue).Sum(e => e.MaxScore);
            var pct = possible > 0m ? Math.Round(earned / possible * 100m, 1) : 0m;

            overallEarned += earned;
            overallPossible += possible;

            sections.Add(new StudentGradebookGroupSectionDto(
                grp.GroupId,
                grp.GroupName,
                grp.CourseName,
                grp.TeacherName,
                entries.OrderByDescending(e => e.DateUtc).ToList(),
                Math.Round(earned, 2),
                Math.Round(possible, 2),
                pct));
        }

        var overallPct = overallPossible > 0m ? Math.Round(overallEarned / overallPossible * 100m, 1) : 0m;

        return ServiceResult<StudentGradebookDto>.Success(new StudentGradebookDto
        {
            StudentId = student.Id,
            StudentName = student.FullName,
            StudentCode = student.StudentCode,
            Groups = sections,
            OverallEarned = Math.Round(overallEarned, 2),
            OverallPossible = Math.Round(overallPossible, 2),
            OverallPercentage = overallPct
        });
    }

    public async Task<ServiceResult<ManualGradeFormDto>> GetManualGradeForEditAsync(int gradeId, CancellationToken ct = default)
    {
        if (!CanManageGradebook())
            return ServiceResult<ManualGradeFormDto>.Forbidden();

        var grade = await _db.Grades.AsNoTracking().FirstOrDefaultAsync(g => g.Id == gradeId, ct);
        if (grade == null)
            return ServiceResult<ManualGradeFormDto>.NotFound("Grade record not found.");

        if (!await _ownership.CanAccessGroupAsync(grade.GroupId, ct))
            return ServiceResult<ManualGradeFormDto>.Forbidden();

        return ServiceResult<ManualGradeFormDto>.Success(new ManualGradeFormDto
        {
            Id = grade.Id,
            GroupId = grade.GroupId,
            StudentId = grade.StudentId,
            Title = grade.Title,
            Score = grade.Score,
            MaxScore = grade.MaxScore,
            Notes = grade.Notes,
            RowVersionBase64 = Convert.ToBase64String(grade.RowVersion)
        });
    }

    public async Task<ServiceResult<int>> CreateManualGradeAsync(ManualGradeFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageGradebook())
            return ServiceResult<int>.Forbidden();

        if (!await _ownership.CanAccessGroupAsync(dto.GroupId, ct))
            return ServiceResult<int>.Forbidden();

        var enrolled = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == dto.GroupId && e.StudentId == dto.StudentId && e.Status == EnrollmentStatus.Active, ct);
        if (!enrolled)
            return ServiceResult<int>.Validation("Student is not actively enrolled in this group.");

        if (string.IsNullOrWhiteSpace(dto.Title))
            return ServiceResult<int>.Validation("Grade title is required.");

        if (dto.MaxScore <= 0m || dto.Score < 0m || dto.Score > dto.MaxScore)
            return ServiceResult<int>.Validation($"Score must be between 0 and MaxScore ({dto.MaxScore:N2}).");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var grade = new Grade
        {
            GroupId = dto.GroupId,
            StudentId = dto.StudentId,
            Title = dto.Title.Trim(),
            Score = Math.Round(dto.Score, 2),
            MaxScore = Math.Round(dto.MaxScore, 2),
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()
        };

        _db.Grades.Add(grade);
        await _db.SaveChangesAsync(ct);

        // BR-16: Audit manual grade creation
        _audit.Stage(
            "ManualGradeCreated",
            nameof(Grade),
            grade.Id.ToString(),
            null,
            new { grade.GroupId, grade.StudentId, grade.Title, grade.Score, grade.MaxScore });

        await StageGradeNotificationAsync(grade.StudentId, grade.Title, grade.Score, grade.MaxScore, ct);

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int>.Success(grade.Id);
    }

    public async Task<ServiceResult> UpdateManualGradeAsync(ManualGradeFormDto dto, CancellationToken ct = default)
    {
        if (!CanManageGradebook())
            return ServiceResult.Forbidden();

        var grade = await _db.Grades.FirstOrDefaultAsync(g => g.Id == dto.Id, ct);
        if (grade == null)
            return ServiceResult.NotFound("Grade record not found.");

        if (!await _ownership.CanAccessGroupAsync(grade.GroupId, ct))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Title))
            return ServiceResult.Validation("Grade title is required.");

        if (dto.MaxScore <= 0m || dto.Score < 0m || dto.Score > dto.MaxScore)
            return ServiceResult.Validation($"Score must be between 0 and MaxScore ({dto.MaxScore:N2}).");

        // BR-10: Optimistic concurrency check
        if (grade.RowVersion.Length > 0)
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

            if (!providedBytes.SequenceEqual(grade.RowVersion))
                return ServiceResult.Conflict();

            _db.Entry(grade).Property(g => g.RowVersion).OriginalValue = providedBytes;
        }

        var oldState = new { grade.Title, grade.Score, grade.MaxScore, grade.Notes };

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        grade.Title = dto.Title.Trim();
        grade.Score = Math.Round(dto.Score, 2);
        grade.MaxScore = Math.Round(dto.MaxScore, 2);
        grade.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

        // BR-16: Audit grade edit
        _audit.Stage(
            "ManualGradeUpdated",
            nameof(Grade),
            grade.Id.ToString(),
            oldState,
            new { grade.Title, grade.Score, grade.MaxScore, grade.Notes });

        await StageGradeNotificationAsync(grade.StudentId, grade.Title, grade.Score, grade.MaxScore, ct);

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

    public async Task<ServiceResult> DeleteManualGradeAsync(int gradeId, CancellationToken ct = default)
    {
        if (!CanManageGradebook())
            return ServiceResult.Forbidden();

        var grade = await _db.Grades.FirstOrDefaultAsync(g => g.Id == gradeId, ct);
        if (grade == null)
            return ServiceResult.NotFound("Grade record not found.");

        if (!await _ownership.CanAccessGroupAsync(grade.GroupId, ct))
            return ServiceResult.Forbidden();

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        _audit.Stage(
            "ManualGradeDeleted",
            nameof(Grade),
            grade.Id.ToString(),
            new { grade.GroupId, grade.StudentId, grade.Title, grade.Score, grade.MaxScore },
            null);

        _db.Grades.Remove(grade);
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!CanManageGradebook()) return Array.Empty<LookupOptionDto>();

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

    public async Task<IReadOnlyList<LookupOptionDto>> GetGroupStudentOptionsAsync(int groupId, CancellationToken ct = default)
    {
        if (!CanManageGradebook() || !await _ownership.CanAccessGroupAsync(groupId, ct))
            return Array.Empty<LookupOptionDto>();

        return await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == groupId && e.Status == EnrollmentStatus.Active)
            .OrderBy(e => e.Student.FullName)
            .Select(e => new LookupOptionDto(e.StudentId, $"{e.Student.FullName} ({e.Student.StudentCode})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleStudentOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.IsInRole(nameof(RoleName.Assistant)))
            return Array.Empty<LookupOptionDto>();

        var query = _db.Students.AsNoTracking().Where(s => !s.IsDeleted);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(s => s.Enrollments.Any(e => e.Status == EnrollmentStatus.Active && e.Group.TeacherId == tid));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(s => s.Id == sid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(s => _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == s.Id));
        }
        else if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            return Array.Empty<LookupOptionDto>();
        }

        return await query.OrderBy(s => s.FullName)
            .Select(s => new LookupOptionDto(s.Id, $"{s.FullName} ({s.StudentCode})"))
            .ToListAsync(ct);
    }

    private async Task StageGradeNotificationAsync(int studentId, string title, decimal score, decimal maxScore, CancellationToken ct)
    {
        var studentUserId = await _db.Students.AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => s.UserId)
            .FirstOrDefaultAsync(ct);

        if (!string.IsNullOrWhiteSpace(studentUserId))
        {
            _notifications.StageInApp(
                studentUserId,
                $"تقييم جديد / Grade Recorded: {title}",
                $"تم رصد درجة '{title}': {score:N2} / {maxScore:N2}.",
                NotificationType.SubmissionGraded,
                "/Gradebook");
        }
    }

    private bool CanManageGradebook() =>
        _currentUser.IsAuthenticated
        && (_currentUser.IsInRole(nameof(RoleName.Admin)) || _currentUser.IsInRole(nameof(RoleName.Teacher)));
}
