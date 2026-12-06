using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class GroupService : IGroupService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IConflictChecker _conflictChecker;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public GroupService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IConflictChecker conflictChecker,
        INotificationService notifications,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _conflictChecker = conflictChecker;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<PagedResult<GroupListItemDto>> GetPagedAsync(
        string? search,
        int? courseId,
        int? teacherId,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<GroupListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return EmptyPage(page, size);

        var query = _db.Groups.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // Center-wide
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var canSee = await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct);
            if (!canSee) return EmptyPage(page, size);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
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
        else
        {
            return EmptyPage(page, size);
        }

        if (courseId.HasValue)
            query = query.Where(g => g.CourseId == courseId.Value);

        if (teacherId.HasValue)
            query = query.Where(g => g.TeacherId == teacherId.Value);

        if (isActive.HasValue)
            query = query.Where(g => g.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(g =>
                g.Name.Contains(term)
                || g.Course.Name.Contains(term)
                || g.Teacher.FullName.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(g => g.IsActive)
            .ThenBy(g => g.Name)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(g => new GroupListItemDto(
                g.Id,
                g.Name,
                g.CourseId,
                g.Course.Name,
                g.TeacherId,
                g.Teacher.FullName,
                g.Capacity,
                g.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                g.WaitlistEntries.Count(w => w.Status == WaitlistStatus.Waiting),
                g.Level,
                g.IsActive))
            .ToListAsync(ct);

        return new PagedResult<GroupListItemDto> { Items = items, PageNumber = page, PageSize = size, TotalCount = total };
    }

    public async Task<ServiceResult<GroupDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessGroupAsync(id, ct))
            return ServiceResult<GroupDetailDto>.Forbidden();

        var group = await _db.Groups.AsNoTracking()
            .Where(g => g.Id == id)
            .Select(g => new GroupDetailDto
            {
                Id = g.Id,
                Name = g.Name,
                CourseId = g.CourseId,
                CourseName = g.Course.Name,
                TeacherId = g.TeacherId,
                TeacherName = g.Teacher.FullName,
                Capacity = g.Capacity,
                ActiveEnrollmentsCount = g.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                Level = g.Level,
                IsActive = g.IsActive,
                Schedules = g.Schedules
                    .Where(gs => gs.IsActive)
                    .OrderBy(gs => gs.DayOfWeek)
                    .ThenBy(gs => gs.StartTime)
                    .Select(gs => new GroupScheduleDto(
                        gs.Id,
                        gs.GroupId,
                        gs.RoomId,
                        gs.Room.Name,
                        gs.TermId,
                        gs.Term.Name,
                        gs.DayOfWeek,
                        gs.StartTime,
                        gs.EndTime,
                        gs.IsActive))
                    .ToList(),
                Enrollments = g.Enrollments
                    .Where(e => e.Status == EnrollmentStatus.Active)
                    .OrderBy(e => e.Student.FullName)
                    .Select(e => new GroupEnrollmentDto(
                        e.Id,
                        e.StudentId,
                        e.Student.FullName,
                        e.Student.StudentCode,
                        e.Student.Phone,
                        e.Status,
                        e.EnrolledAt))
                    .ToList(),
                Waitlist = g.WaitlistEntries
                    .Where(w => w.Status == WaitlistStatus.Waiting)
                    .OrderBy(w => w.Position)
                    .ThenBy(w => w.Id)
                    .Select(w => new GroupWaitlistDto(
                        w.Id,
                        w.StudentId,
                        w.Student.FullName,
                        w.Student.StudentCode,
                        w.Position,
                        w.Status,
                        w.RequestedAt))
                    .ToList(),
                UpcomingSessions = g.Sessions
                    .OrderBy(s => s.StartAtUtc)
                    .Take(20)
                    .Select(s => new GroupSessionSummaryDto(
                        s.Id,
                        s.StartAtUtc,
                        s.EndAtUtc,
                        s.Room != null ? s.Room.Name : null,
                        s.Status,
                        s.IsMakeup))
                    .ToList()
            })
            .FirstOrDefaultAsync(ct);

        return group == null ? ServiceResult<GroupDetailDto>.NotFound("Group not found.") : ServiceResult<GroupDetailDto>.Success(group);
    }

    public async Task<ServiceResult<int>> CreateAsync(GroupFormDto dto, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult<int>.Validation("Group name is required.");

        if (dto.Capacity <= 0)
            return ServiceResult<int>.Validation("Group capacity must be greater than zero.");

        var courseExists = await _db.Courses.AsNoTracking().AnyAsync(c => c.Id == dto.CourseId, ct);
        if (!courseExists)
            return ServiceResult<int>.Validation("Selected course was not found.");

        var teacherExists = await _db.Teachers.AsNoTracking().AnyAsync(t => t.Id == dto.TeacherId && t.IsActive && !t.IsDeleted, ct);
        if (!teacherExists)
            return ServiceResult<int>.Validation("Selected teacher must be active.");

        var group = new Group
        {
            Name = dto.Name.Trim(),
            CourseId = dto.CourseId,
            TeacherId = dto.TeacherId,
            Capacity = dto.Capacity,
            Level = string.IsNullOrWhiteSpace(dto.Level) ? null : dto.Level.Trim(),
            IsActive = dto.IsActive
        };

        _db.Groups.Add(group);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("GroupCreated", nameof(Group), group.Id.ToString(), null, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(group.Id);
    }

    public async Task<ServiceResult> UpdateAsync(GroupFormDto dto, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult.Validation("Group name is required.");

        if (dto.Capacity <= 0)
            return ServiceResult.Validation("Group capacity must be greater than zero.");

        var group = await _db.Groups.FirstOrDefaultAsync(g => g.Id == dto.Id, ct);
        if (group == null)
            return ServiceResult.NotFound("Group not found.");

        var activeCount = await _db.Enrollments.AsNoTracking()
            .CountAsync(e => e.GroupId == dto.Id && e.Status == EnrollmentStatus.Active, ct);

        if (dto.Capacity < activeCount)
            return ServiceResult.Validation($"Capacity cannot be less than current active enrollments ({activeCount}).");

        var oldTeacherId = group.TeacherId;
        if (oldTeacherId != dto.TeacherId)
        {
            var schedules = await _db.GroupSchedules.AsNoTracking()
                .Where(gs => gs.GroupId == group.Id && gs.IsActive)
                .ToListAsync(ct);

            foreach (var sch in schedules)
            {
                var conflict = await _conflictChecker.HasScheduleConflictAsync(
                    dto.TeacherId, sch.RoomId, sch.TermId, sch.DayOfWeek, sch.StartTime, sch.EndTime, sch.Id, group.Id, ct);
                if (conflict.HasConflict && conflict.Conflicts.Any(c => c.ConflictType == "Teacher"))
                {
                    return ServiceResult.Validation(conflict.Summary);
                }
            }
        }

        var oldVal = new { group.Name, group.CourseId, group.TeacherId, group.Capacity, group.Level, group.IsActive };
        group.Name = dto.Name.Trim();
        group.CourseId = dto.CourseId;
        group.TeacherId = dto.TeacherId;
        group.Capacity = dto.Capacity;
        group.Level = string.IsNullOrWhiteSpace(dto.Level) ? null : dto.Level.Trim();
        group.IsActive = dto.IsActive;

        _audit.Stage("GroupUpdated", nameof(Group), group.Id.ToString(), oldVal, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<GroupScheduleCreatedDto>> AddScheduleAsync(
        GroupScheduleCreateDto dto,
        CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult<GroupScheduleCreatedDto>.Forbidden();

        if (dto.EndTime <= dto.StartTime)
            return ServiceResult<GroupScheduleCreatedDto>.Validation("End time must be after start time.");

        var group = await _db.Groups.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == dto.GroupId && g.IsActive, ct);
        if (group == null)
            return ServiceResult<GroupScheduleCreatedDto>.NotFound("Active group not found.");

        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == dto.RoomId, ct);
        if (room == null || !room.IsActive)
            return ServiceResult<GroupScheduleCreatedDto>.Validation("Selected room must exist and be active.");

        var term = await _db.AcademicTerms.AsNoTracking().FirstOrDefaultAsync(t => t.Id == dto.TermId, ct);
        if (term == null)
            return ServiceResult<GroupScheduleCreatedDto>.Validation("Selected academic term was not found.");

        // BR-02: Conflict detection across teacher, room, and already-enrolled students
        var conflict = await _conflictChecker.HasScheduleConflictAsync(
            group.TeacherId, dto.RoomId, dto.TermId, dto.DayOfWeek, dto.StartTime, dto.EndTime,
            excludeScheduleId: null, groupId: group.Id, ct: ct);

        if (conflict.HasConflict)
            return ServiceResult<GroupScheduleCreatedDto>.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var schedule = new GroupSchedule
        {
            GroupId = group.Id,
            RoomId = room.Id,
            TermId = term.Id,
            DayOfWeek = dto.DayOfWeek,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            IsActive = true
        };

        _db.GroupSchedules.Add(schedule);
        await _db.SaveChangesAsync(ct);

        // Automatic session generation across Term [StartDate .. EndDate]
        var generatedSessions = new List<Session>();
        var currentDate = term.StartDate.Date;
        var endDate = term.EndDate.Date;

        while (currentDate <= endDate)
        {
            if (currentDate.DayOfWeek == dto.DayOfWeek)
            {
                generatedSessions.Add(new Session
                {
                    GroupId = group.Id,
                    GroupScheduleId = schedule.Id,
                    RoomId = room.Id,
                    StartAtUtc = CairoTimeConverter.ToUtc(currentDate, dto.StartTime),
                    EndAtUtc = CairoTimeConverter.ToUtc(currentDate, dto.EndTime),
                    Status = SessionStatus.Scheduled,
                    IsMakeup = false
                });
            }
            currentDate = currentDate.AddDays(1);
        }

        if (generatedSessions.Count > 0)
        {
            _db.Sessions.AddRange(generatedSessions);
        }

        _audit.Stage("GroupScheduleAdded", nameof(GroupSchedule), schedule.Id.ToString(), null,
            new { schedule.GroupId, schedule.RoomId, schedule.TermId, schedule.DayOfWeek, GeneratedSessions = generatedSessions.Count });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<GroupScheduleCreatedDto>.Success(
            new GroupScheduleCreatedDto(schedule.Id, generatedSessions.Count));
    }

    public async Task<ServiceResult> DeleteScheduleAsync(int scheduleId, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult.Forbidden();

        var schedule = await _db.GroupSchedules.FirstOrDefaultAsync(gs => gs.Id == scheduleId, ct);
        if (schedule == null)
            return ServiceResult.NotFound("Schedule slot not found.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        schedule.IsActive = false;

        var now = DateTime.UtcNow;
        var futureScheduled = await _db.Sessions
            .Where(s => s.GroupScheduleId == scheduleId
                     && s.Status == SessionStatus.Scheduled
                     && s.StartAtUtc >= now)
            .ToListAsync(ct);

        foreach (var sess in futureScheduled)
        {
            sess.Status = SessionStatus.Cancelled;
            sess.Notes = string.IsNullOrWhiteSpace(sess.Notes)
                ? "Schedule slot removed."
                : $"{sess.Notes} | Schedule slot removed.";
        }

        _audit.Stage("GroupScheduleRemoved", nameof(GroupSchedule), scheduleId.ToString(),
            new { IsActive = true }, new { IsActive = false, CancelledSessions = futureScheduled.Count });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<EnrollmentOutcomeDto>> EnrollStudentAsync(
        int groupId,
        int studentId,
        CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult<EnrollmentOutcomeDto>.Forbidden();

        var group = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId && g.IsActive, ct);
        if (group == null)
            return ServiceResult<EnrollmentOutcomeDto>.NotFound("Active group not found.");

        var student = await _db.Students.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == studentId && !s.IsDeleted, ct);
        if (student == null)
            return ServiceResult<EnrollmentOutcomeDto>.NotFound("Active student not found.");

        var alreadyEnrolled = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == groupId && e.StudentId == studentId && e.Status == EnrollmentStatus.Active, ct);
        if (alreadyEnrolled)
            return ServiceResult<EnrollmentOutcomeDto>.Validation("Student is already actively enrolled in this group.");

        var alreadyWaiting = await _db.WaitlistEntries.AsNoTracking()
            .AnyAsync(w => w.GroupId == groupId && w.StudentId == studentId && w.Status == WaitlistStatus.Waiting, ct);
        if (alreadyWaiting)
            return ServiceResult<EnrollmentOutcomeDto>.Validation("Student is already on the waitlist for this group.");

        // BR-02: Student schedule overlap check
        var conflict = await _conflictChecker.HasStudentConflictAsync(studentId, groupId, ct: ct);
        if (conflict.HasConflict)
            return ServiceResult<EnrollmentOutcomeDto>.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        // BR-01: Capacity check
        var activeCount = await _db.Enrollments
            .CountAsync(e => e.GroupId == groupId && e.Status == EnrollmentStatus.Active, ct);

        if (activeCount < group.Capacity)
        {
            var enrollment = new Enrollment
            {
                GroupId = groupId,
                StudentId = studentId,
                Status = EnrollmentStatus.Active,
                EnrolledAt = DateTime.UtcNow
            };
            _db.Enrollments.Add(enrollment);
            _notifications.StageInApp(
                student.UserId,
                "تم التسجيل في المجموعة",
                $"تم تسجيلك بنجاح في مجموعة {group.Name}.",
                NotificationType.System,
                $"/Groups/Details/{group.Id}");
            _audit.Stage("StudentEnrolled", nameof(Enrollment), $"{groupId}:{studentId}", null,
                new { groupId, studentId, Status = nameof(EnrollmentStatus.Active) });

            await _db.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);

            return ServiceResult<EnrollmentOutcomeDto>.Success(new EnrollmentOutcomeDto(true, false, null));
        }
        else
        {
            var maxPosition = await _db.WaitlistEntries
                .Where(w => w.GroupId == groupId && w.Status == WaitlistStatus.Waiting)
                .Select(w => (int?)w.Position)
                .MaxAsync(ct) ?? 0;

            var nextPos = maxPosition + 1;
            var waitlist = new WaitlistEntry
            {
                GroupId = groupId,
                StudentId = studentId,
                Status = WaitlistStatus.Waiting,
                Position = nextPos,
                RequestedAt = DateTime.UtcNow
            };
            _db.WaitlistEntries.Add(waitlist);
            _audit.Stage("StudentWaitlisted", nameof(WaitlistEntry), $"{groupId}:{studentId}", null,
                new { groupId, studentId, Position = nextPos });

            await _db.SaveChangesAsync(ct);
            if (tx != null) await tx.CommitAsync(ct);

            return ServiceResult<EnrollmentOutcomeDto>.Success(new EnrollmentOutcomeDto(false, true, nextPos));
        }
    }

    public async Task<ServiceResult<int?>> DropEnrollmentAsync(int enrollmentId, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult<int?>.Forbidden();

        var enrollment = await _db.Enrollments.FirstOrDefaultAsync(e => e.Id == enrollmentId, ct);
        if (enrollment == null)
            return ServiceResult<int?>.NotFound("Enrollment not found.");

        if (enrollment.Status != EnrollmentStatus.Active)
            return ServiceResult<int?>.Validation("Only active enrollments can be dropped.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        enrollment.Status = EnrollmentStatus.Dropped;
        _audit.Stage("EnrollmentDropped", nameof(Enrollment), enrollment.Id.ToString(),
            new { Status = nameof(EnrollmentStatus.Active) },
            new { Status = nameof(EnrollmentStatus.Dropped) });

        var promotedStudentId = await PromoteFirstEligibleFromWaitlistAsync(enrollment.GroupId, ct);

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int?>.Success(promotedStudentId);
    }

    public async Task<ServiceResult<int?>> TransferStudentAsync(
        int enrollmentId,
        int targetGroupId,
        CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult<int?>.Forbidden();

        var source = await _db.Enrollments
            .Include(e => e.Student)
            .FirstOrDefaultAsync(e => e.Id == enrollmentId, ct);
        if (source == null)
            return ServiceResult<int?>.NotFound("Enrollment not found.");

        if (source.Status != EnrollmentStatus.Active)
            return ServiceResult<int?>.Validation("Only active enrollments can be transferred.");

        if (source.GroupId == targetGroupId)
            return ServiceResult<int?>.Validation("Target group must be different from current group.");

        var targetGroup = await _db.Groups.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == targetGroupId && g.IsActive, ct);
        if (targetGroup == null)
            return ServiceResult<int?>.NotFound("Target active group not found.");

        var alreadyInTarget = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == targetGroupId && e.StudentId == source.StudentId && e.Status == EnrollmentStatus.Active, ct);
        if (alreadyInTarget)
            return ServiceResult<int?>.Validation("Student is already enrolled in the target group.");

        var targetActiveCount = await _db.Enrollments.AsNoTracking()
            .CountAsync(e => e.GroupId == targetGroupId && e.Status == EnrollmentStatus.Active, ct);
        if (targetActiveCount >= targetGroup.Capacity)
            return ServiceResult<int?>.Validation("Target group is at full capacity.");

        // Check conflict excluding the group the student is transferring OUT of
        var conflict = await _conflictChecker.HasStudentConflictAsync(
            source.StudentId, targetGroupId, excludeGroupId: source.GroupId, ct: ct);
        if (conflict.HasConflict)
            return ServiceResult<int?>.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var sourceGroupId = source.GroupId;
        source.Status = EnrollmentStatus.Transferred;

        var newEnrollment = new Enrollment
        {
            GroupId = targetGroupId,
            StudentId = source.StudentId,
            Status = EnrollmentStatus.Active,
            EnrolledAt = DateTime.UtcNow
        };
        _db.Enrollments.Add(newEnrollment);

        // If student had a waiting entry in targetGroup, mark it promoted/cancelled cleanly
        var targetWaitlist = await _db.WaitlistEntries
            .Where(w => w.GroupId == targetGroupId && w.StudentId == source.StudentId && w.Status == WaitlistStatus.Waiting)
            .ToListAsync(ct);
        foreach (var tw in targetWaitlist)
        {
            tw.Status = WaitlistStatus.Promoted;
        }

        _notifications.StageInApp(
            source.Student.UserId,
            "تم نقلك لمجموعة جديدة",
            $"تم نقلك بنجاح إلى مجموعة {targetGroup.Name}.",
            NotificationType.SessionChange,
            $"/Groups/Details/{targetGroupId}");

        _audit.Stage("StudentTransferred", nameof(Enrollment), source.Id.ToString(),
            new { GroupId = sourceGroupId, Status = nameof(EnrollmentStatus.Active) },
            new { TargetGroupId = targetGroupId, Status = nameof(EnrollmentStatus.Transferred) });

        var promotedStudentId = await PromoteFirstEligibleFromWaitlistAsync(sourceGroupId, ct);

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int?>.Success(promotedStudentId);
    }

    public async Task<ServiceResult> PromoteWaitlistEntryAsync(int waitlistEntryId, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult.Forbidden();

        var entry = await _db.WaitlistEntries
            .Include(w => w.Student)
            .Include(w => w.Group)
            .FirstOrDefaultAsync(w => w.Id == waitlistEntryId, ct);

        if (entry == null)
            return ServiceResult.NotFound("Waitlist entry not found.");

        if (entry.Status != WaitlistStatus.Waiting)
            return ServiceResult.Validation("Only waiting entries can be promoted.");

        var activeCount = await _db.Enrollments.AsNoTracking()
            .CountAsync(e => e.GroupId == entry.GroupId && e.Status == EnrollmentStatus.Active, ct);
        if (activeCount >= entry.Group.Capacity)
            return ServiceResult.Validation("Group is currently at full capacity.");

        var conflict = await _conflictChecker.HasStudentConflictAsync(entry.StudentId, entry.GroupId, ct: ct);
        if (conflict.HasConflict)
            return ServiceResult.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        entry.Status = WaitlistStatus.Promoted;
        _db.Enrollments.Add(new Enrollment
        {
            GroupId = entry.GroupId,
            StudentId = entry.StudentId,
            Status = EnrollmentStatus.Active,
            EnrolledAt = DateTime.UtcNow
        });

        _notifications.StageInApp(
            entry.Student.UserId,
            "تمت ترقيتك من قائمة الانتظار",
            $"أصبح لديك مقعد متاح وتم تسجيلك في مجموعة {entry.Group.Name}.",
            NotificationType.System,
            $"/Groups/Details/{entry.GroupId}");

        _audit.Stage("WaitlistPromoted", nameof(WaitlistEntry), entry.Id.ToString(),
            new { Status = nameof(WaitlistStatus.Waiting) },
            new { Status = nameof(WaitlistStatus.Promoted) });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> CancelWaitlistEntryAsync(int waitlistEntryId, CancellationToken ct = default)
    {
        if (!await CanManageScheduleAsync(ct))
            return ServiceResult.Forbidden();

        var entry = await _db.WaitlistEntries.FirstOrDefaultAsync(w => w.Id == waitlistEntryId, ct);
        if (entry == null)
            return ServiceResult.NotFound("Waitlist entry not found.");

        if (entry.Status != WaitlistStatus.Waiting)
            return ServiceResult.Validation("Only waiting entries can be cancelled.");

        entry.Status = WaitlistStatus.Cancelled;
        _audit.Stage("WaitlistCancelled", nameof(WaitlistEntry), entry.Id.ToString(),
            new { Status = nameof(WaitlistStatus.Waiting) },
            new { Status = nameof(WaitlistStatus.Cancelled) });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetActiveGroupOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Groups.AsNoTracking()
            .Where(g => g.IsActive)
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} - {g.Course.Name}"))
            .ToListAsync(ct);
    }

    private async Task<int?> PromoteFirstEligibleFromWaitlistAsync(int groupId, CancellationToken ct)
    {
        var group = await _db.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == groupId && g.IsActive, ct);
        if (group == null) return null;

        var waitingList = await _db.WaitlistEntries
            .Include(w => w.Student)
            .Where(w => w.GroupId == groupId && w.Status == WaitlistStatus.Waiting && !w.Student.IsDeleted)
            .OrderBy(w => w.Position)
            .ThenBy(w => w.Id)
            .ToListAsync(ct);

        foreach (var candidate in waitingList)
        {
            var conflict = await _conflictChecker.HasStudentConflictAsync(candidate.StudentId, groupId, ct: ct);
            if (conflict.HasConflict) continue;

            candidate.Status = WaitlistStatus.Promoted;
            _db.Enrollments.Add(new Enrollment
            {
                GroupId = groupId,
                StudentId = candidate.StudentId,
                Status = EnrollmentStatus.Active,
                EnrolledAt = DateTime.UtcNow
            });

            _notifications.StageInApp(
                candidate.Student.UserId,
                "تمت ترقيتك من قائمة الانتظار",
                $"تم تسجيلك تلقائياً في مجموعة {group.Name} بعد توفر مقعد.",
                NotificationType.System,
                $"/Groups/Details/{groupId}");

            _audit.Stage("WaitlistAutoPromoted", nameof(WaitlistEntry), candidate.Id.ToString(),
                new { Status = nameof(WaitlistStatus.Waiting) },
                new { Status = nameof(WaitlistStatus.Promoted), candidate.StudentId });

            return candidate.StudentId;
        }

        return null;
    }

    private async Task<bool> CanManageScheduleAsync(CancellationToken ct)
    {
        return _currentUser.IsInRole(nameof(RoleName.Admin))
            || (_currentUser.IsInRole(nameof(RoleName.Assistant))
                && await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct));
    }

    private static PagedResult<GroupListItemDto> EmptyPage(int page, int size) =>
        new() { Items = Array.Empty<GroupListItemDto>(), PageNumber = page, PageSize = size, TotalCount = 0 };
}
