using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class SessionService : ISessionService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IConflictChecker _conflictChecker;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public SessionService(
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

    public async Task<PagedResult<SessionListItemDto>> GetPagedAsync(
        int? groupId,
        SessionStatus? status,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<SessionListItemDto>.Normalize(pageNumber, pageSize);

        if (!_currentUser.IsAuthenticated)
            return EmptyPage(page, size);

        var query = _db.Sessions.AsNoTracking().AsQueryable();

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            // Center-wide
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var canSee = await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct);
            if (!canSee) return EmptyPage(page, size);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(s => s.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(s => s.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            query = query.Where(s => s.Group.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active
                && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }
        else
        {
            return EmptyPage(page, size);
        }

        if (groupId.HasValue)
            query = query.Where(s => s.GroupId == groupId.Value);

        if (status.HasValue)
            query = query.Where(s => s.Status == status.Value);

        if (fromDateCairo.HasValue)
        {
            var fromUtc = CairoTimeConverter.ToUtc(fromDateCairo.Value.Date, TimeSpan.Zero);
            query = query.Where(s => s.StartAtUtc >= fromUtc);
        }

        if (toDateCairo.HasValue)
        {
            var toUtc = CairoTimeConverter.ToUtc(toDateCairo.Value.Date.AddDays(1), TimeSpan.Zero);
            query = query.Where(s => s.StartAtUtc < toUtc);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.StartAtUtc)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(s => new SessionListItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.TeacherId,
                s.Group.Teacher.FullName,
                s.RoomId,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status,
                s.IsMakeup,
                s.OriginalSessionId,
                s.Notes))
            .ToListAsync(ct);

        return new PagedResult<SessionListItemDto> { Items = items, PageNumber = page, PageSize = size, TotalCount = total };
    }

    public async Task<ServiceResult<SessionListItemDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessSessionAsync(id, ct))
            return ServiceResult<SessionListItemDto>.Forbidden();

        var session = await _db.Sessions.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SessionListItemDto(
                s.Id,
                s.GroupId,
                s.Group.Name,
                s.Group.Course.Name,
                s.Group.TeacherId,
                s.Group.Teacher.FullName,
                s.RoomId,
                s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status,
                s.IsMakeup,
                s.OriginalSessionId,
                s.Notes))
            .FirstOrDefaultAsync(ct);

        return session == null
            ? ServiceResult<SessionListItemDto>.NotFound("Session not found.")
            : ServiceResult<SessionListItemDto>.Success(session);
    }

    public async Task<ServiceResult> CancelAsync(int sessionId, string? notes, CancellationToken ct = default)
    {
        if (!await CanManageSessionsAsync(ct))
            return ServiceResult.Forbidden();

        var session = await _db.Sessions
            .Include(s => s.Group)
            .ThenInclude(g => g.Teacher)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);

        if (session == null)
            return ServiceResult.NotFound("Session not found.");

        if (session.Status != SessionStatus.Scheduled && session.Status != SessionStatus.Rescheduled)
            return ServiceResult.Validation("Only scheduled or rescheduled sessions can be cancelled.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var oldStatus = session.Status;
        session.Status = SessionStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(notes))
        {
            session.Notes = notes.Trim();
        }

        var cairoWhen = CairoTimeConverter.ToCairo(session.StartAtUtc).ToString("yyyy-MM-dd HH:mm");
        await NotifyAffectedUsersAsync(
            session.GroupId,
            session.Group.Teacher.UserId,
            "إلغاء حصة",
            $"تم إلغاء حصة {session.Group.Name} المقررة في {cairoWhen}.",
            $"/Sessions/Details/{session.Id}",
            ct);

        _audit.Stage("SessionCancelled", nameof(Session), session.Id.ToString(),
            new { Status = oldStatus.ToString() },
            new { Status = nameof(SessionStatus.Cancelled), session.Notes });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RescheduleAsync(SessionRescheduleDto dto, CancellationToken ct = default)
    {
        if (!await CanManageSessionsAsync(ct))
            return ServiceResult.Forbidden();

        if (dto.EndTime <= dto.StartTime)
            return ServiceResult.Validation("End time must be after start time.");

        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == dto.RoomId, ct);
        if (room == null || !room.IsActive)
            return ServiceResult.Validation("Selected room must exist and be active.");

        var session = await _db.Sessions
            .Include(s => s.Group)
            .ThenInclude(g => g.Teacher)
            .FirstOrDefaultAsync(s => s.Id == dto.SessionId, ct);

        if (session == null)
            return ServiceResult.NotFound("Session not found.");

        if (session.Status != SessionStatus.Scheduled && session.Status != SessionStatus.Rescheduled)
            return ServiceResult.Validation("Only scheduled or rescheduled sessions can be rescheduled.");

        var newStartUtc = CairoTimeConverter.ToUtc(dto.CairoDate.Date, dto.StartTime);
        var newEndUtc = CairoTimeConverter.ToUtc(dto.CairoDate.Date, dto.EndTime);

        var conflict = await _conflictChecker.HasSessionConflictAsync(
            session.GroupId, dto.RoomId, newStartUtc, newEndUtc, excludeSessionId: session.Id, ct: ct);

        if (conflict.HasConflict)
            return ServiceResult.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var oldState = new { session.RoomId, session.StartAtUtc, session.EndAtUtc, session.Status };

        session.RoomId = dto.RoomId;
        session.StartAtUtc = newStartUtc;
        session.EndAtUtc = newEndUtc;
        session.Status = SessionStatus.Rescheduled;
        if (!string.IsNullOrWhiteSpace(dto.Notes))
        {
            session.Notes = dto.Notes.Trim();
        }

        var cairoWhen = $"{dto.CairoDate:yyyy-MM-dd} {dto.StartTime:hh\\:mm}-{dto.EndTime:hh\\:mm}";
        await NotifyAffectedUsersAsync(
            session.GroupId,
            session.Group.Teacher.UserId,
            "تغيير موعد حصة",
            $"تم تأجيل حصة {session.Group.Name} إلى {cairoWhen} ({room.Name}).",
            $"/Sessions/Details/{session.Id}",
            ct);

        _audit.Stage("SessionRescheduled", nameof(Session), session.Id.ToString(), oldState,
            new { session.RoomId, session.StartAtUtc, session.EndAtUtc, Status = nameof(SessionStatus.Rescheduled) });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult<int>> CreateMakeupAsync(SessionMakeupDto dto, CancellationToken ct = default)
    {
        if (!await CanManageSessionsAsync(ct))
            return ServiceResult<int>.Forbidden();

        if (dto.EndTime <= dto.StartTime)
            return ServiceResult<int>.Validation("End time must be after start time.");

        var room = await _db.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == dto.RoomId, ct);
        if (room == null || !room.IsActive)
            return ServiceResult<int>.Validation("Selected room must exist and be active.");

        var group = await _db.Groups
            .Include(g => g.Teacher)
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == dto.GroupId && g.IsActive, ct);
        if (group == null)
            return ServiceResult<int>.NotFound("Active group not found.");

        Session? original = null;
        if (dto.OriginalSessionId.HasValue)
        {
            original = await _db.Sessions.FirstOrDefaultAsync(s => s.Id == dto.OriginalSessionId.Value, ct);
            if (original == null)
                return ServiceResult<int>.NotFound("Original session not found.");
            if (original.GroupId != group.Id)
                return ServiceResult<int>.Validation("Original session does not belong to the selected group.");
        }

        var startUtc = CairoTimeConverter.ToUtc(dto.CairoDate.Date, dto.StartTime);
        var endUtc = CairoTimeConverter.ToUtc(dto.CairoDate.Date, dto.EndTime);

        var excludeId = (original != null && dto.CancelOriginalSession) ? original.Id : (int?)null;
        var conflict = await _conflictChecker.HasSessionConflictAsync(
            group.Id, dto.RoomId, startUtc, endUtc, excludeSessionId: excludeId, ct: ct);

        if (conflict.HasConflict)
            return ServiceResult<int>.Validation(conflict.Summary);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        if (original != null && dto.CancelOriginalSession
            && (original.Status == SessionStatus.Scheduled || original.Status == SessionStatus.Rescheduled))
        {
            original.Status = SessionStatus.Cancelled;
        }

        var makeup = new Session
        {
            GroupId = group.Id,
            RoomId = dto.RoomId,
            StartAtUtc = startUtc,
            EndAtUtc = endUtc,
            Status = SessionStatus.Scheduled,
            IsMakeup = true,
            OriginalSessionId = dto.OriginalSessionId,
            Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim()
        };

        _db.Sessions.Add(makeup);
        await _db.SaveChangesAsync(ct);

        var cairoWhen = $"{dto.CairoDate:yyyy-MM-dd} {dto.StartTime:hh\\:mm}-{dto.EndTime:hh\\:mm}";
        await NotifyAffectedUsersAsync(
            group.Id,
            group.Teacher.UserId,
            "حصة تعويضية جديدة",
            $"تمت إضافة حصة تعويضية لمجموعة {group.Name} في {cairoWhen} ({room.Name}).",
            $"/Sessions/Details/{makeup.Id}",
            ct);

        _audit.Stage("MakeupSessionCreated", nameof(Session), makeup.Id.ToString(), null,
            new { makeup.GroupId, makeup.RoomId, makeup.StartAtUtc, makeup.OriginalSessionId });

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult<int>.Success(makeup.Id);
    }

    private async Task NotifyAffectedUsersAsync(
        int groupId,
        string teacherUserId,
        string title,
        string message,
        string linkUrl,
        CancellationToken ct)
    {
        var recipientUserIds = new HashSet<string>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(teacherUserId))
        {
            recipientUserIds.Add(teacherUserId);
        }

        var studentRecipients = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == groupId && e.Status == EnrollmentStatus.Active && !e.Student.IsDeleted)
            .Select(e => new { e.StudentId, e.Student.UserId })
            .ToListAsync(ct);

        var studentIds = studentRecipients.Select(s => s.StudentId).ToList();
        foreach (var sr in studentRecipients)
        {
            if (!string.IsNullOrWhiteSpace(sr.UserId))
                recipientUserIds.Add(sr.UserId);
        }

        if (studentIds.Count > 0)
        {
            var parentUserIds = await _db.ParentStudents.AsNoTracking()
                .Where(ps => studentIds.Contains(ps.StudentId))
                .Select(ps => ps.Parent.UserId)
                .ToListAsync(ct);

            foreach (var pUid in parentUserIds)
            {
                if (!string.IsNullOrWhiteSpace(pUid))
                    recipientUserIds.Add(pUid);
            }
        }

        foreach (var uid in recipientUserIds)
        {
            _notifications.StageInApp(uid, title, message, NotificationType.SessionChange, linkUrl);
        }
    }

    private async Task<bool> CanManageSessionsAsync(CancellationToken ct)
    {
        return _currentUser.IsInRole(nameof(RoleName.Admin))
            || (_currentUser.IsInRole(nameof(RoleName.Assistant))
                && await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct));
    }

    private static PagedResult<SessionListItemDto> EmptyPage(int page, int size) =>
        new() { Items = Array.Empty<SessionListItemDto>(), PageNumber = page, PageSize = size, TotalCount = 0 };
}

public class CalendarService : ICalendarService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;

    public CalendarService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
    }

    public async Task<ServiceResult<WeeklyCalendarDto>> GetWeeklyCalendarAsync(
        DateTime? weekDateCairo,
        int? groupId,
        int? teacherId,
        int? roomId,
        int? studentId,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated)
            return ServiceResult<WeeklyCalendarDto>.Forbidden();

        var anchorCairo = weekDateCairo?.Date ?? CairoTimeConverter.ToCairo(DateTime.UtcNow).Date;
        var weekStartCairo = CairoTimeConverter.GetCairoWeekStartSaturday(anchorCairo);
        var weekEndCairo = weekStartCairo.AddDays(6);

        var weekStartUtc = CairoTimeConverter.ToUtc(weekStartCairo, TimeSpan.Zero);
        var weekEndExclusiveUtc = CairoTimeConverter.ToUtc(weekEndCairo.AddDays(1), TimeSpan.Zero);

        var query = _db.Sessions.AsNoTracking()
            .Where(s => s.StartAtUtc >= weekStartUtc && s.StartAtUtc < weekEndExclusiveUtc);

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            if (studentId.HasValue)
            {
                var sid = studentId.Value;
                query = query.Where(s => s.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
            }
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var canSee = await _ownership.HasAssistantPermissionAsync("CanManageSchedule", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct)
                      || await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct);
            if (!canSee) return ServiceResult<WeeklyCalendarDto>.Forbidden();
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(s => s.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(s => s.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            if (studentId.HasValue)
            {
                if (!await _ownership.CanAccessStudentAsync(studentId.Value, ct))
                    return ServiceResult<WeeklyCalendarDto>.Forbidden();

                var sid = studentId.Value;
                query = query.Where(s => s.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
            }
            else
            {
                query = query.Where(s => s.Group.Enrollments.Any(e =>
                    e.Status == EnrollmentStatus.Active
                    && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
            }
        }
        else
        {
            return ServiceResult<WeeklyCalendarDto>.Forbidden();
        }

        if (groupId.HasValue)
            query = query.Where(s => s.GroupId == groupId.Value);

        if (teacherId.HasValue)
            query = query.Where(s => s.Group.TeacherId == teacherId.Value);

        if (roomId.HasValue)
            query = query.Where(s => s.RoomId == roomId.Value);

        var rawSessions = await query
            .OrderBy(s => s.StartAtUtc)
            .Select(s => new
            {
                s.Id,
                s.GroupId,
                GroupName = s.Group.Name,
                CourseName = s.Group.Course.Name,
                s.Group.TeacherId,
                TeacherName = s.Group.Teacher.FullName,
                s.RoomId,
                RoomName = s.Room != null ? s.Room.Name : "",
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status,
                s.IsMakeup
            })
            .ToListAsync(ct);

        var items = rawSessions.Select(s =>
        {
            var cairoStart = CairoTimeConverter.ToCairo(s.StartAtUtc);
            return new CalendarSessionItemDto(
                s.Id,
                s.GroupId,
                s.GroupName,
                s.CourseName,
                s.TeacherName,
                s.RoomName,
                s.StartAtUtc,
                s.EndAtUtc,
                CairoTimeConverter.GetSaturdayWeekDayIndex(cairoStart.DayOfWeek),
                s.Status,
                s.IsMakeup);
        }).ToList();

        // Check for any teacher or room overlaps among non-cancelled visible sessions
        var detectedConflicts = new List<ConflictItemDto>();
        var activeRaw = rawSessions.Where(s => s.Status != SessionStatus.Cancelled).ToList();
        for (var i = 0; i < activeRaw.Count; i++)
        {
            for (var j = i + 1; j < activeRaw.Count; j++)
            {
                var a = activeRaw[i];
                var b = activeRaw[j];
                if (a.StartAtUtc >= b.EndAtUtc || a.EndAtUtc <= b.StartAtUtc) continue;

                if (a.TeacherId == b.TeacherId)
                {
                    detectedConflicts.Add(new ConflictItemDto(
                        "Teacher",
                        a.TeacherName,
                        $"Teacher '{a.TeacherName}' overlap between '{a.GroupName}' and '{b.GroupName}'.",
                        a.GroupId,
                        a.Id));
                }

                if (a.RoomId.HasValue && a.RoomId == b.RoomId)
                {
                    detectedConflicts.Add(new ConflictItemDto(
                        "Room",
                        a.RoomName,
                        $"Room '{a.RoomName}' overlap between '{a.GroupName}' and '{b.GroupName}'.",
                        a.GroupId,
                        a.Id));
                }
            }
        }

        return ServiceResult<WeeklyCalendarDto>.Success(new WeeklyCalendarDto
        {
            WeekStartCairo = weekStartCairo,
            WeekEndCairo = weekEndCairo,
            Sessions = items,
            DetectedConflicts = detectedConflicts
        });
    }
}
