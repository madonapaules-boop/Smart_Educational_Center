using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: AttendanceService implementing manual sheet upsert (BR-03),
//              idempotent QR check-in (BR-03), history/rates/absence report
//              with role scoping (BR-04, BR-14), audit on edit (BR-16), and
//              parent absence notification trigger (D-20, Part 4.9).
// What is left:// TODO(T3.1): dispatch SMTP email and wa.me WhatsApp link on Absent
// Depends on:  T2.1 (entities, IAuditService, INotificationService, IOwnershipService),
//              T2.2 (groups, sessions, enrollments)
// ═══════════════════════════════════════════════════════════════════════════
public class AttendanceService : IAttendanceService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IOwnershipService _ownership;
    private readonly IAuditService _audit;
    private readonly INotificationService _notifications;
    private readonly ILogger<AttendanceService> _logger;

    public AttendanceService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IOwnershipService ownership,
        IAuditService audit,
        INotificationService notifications,
        ILogger<AttendanceService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _ownership = ownership;
        _audit = audit;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task<ServiceResult<PagedResult<AttendanceSessionSummaryDto>>> GetSessionsPagedAsync(
        int? groupId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated)
            return ServiceResult<PagedResult<AttendanceSessionSummaryDto>>.Forbidden();

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var canTake = await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct);
            var canViewReports = await _ownership.HasAssistantPermissionAsync("CanViewReports", ct);
            if (!canTake && !canViewReports)
                return ServiceResult<PagedResult<AttendanceSessionSummaryDto>>.Forbidden();
        }

        if (groupId.HasValue && !await _ownership.CanAccessGroupAsync(groupId.Value, ct))
            return ServiceResult<PagedResult<AttendanceSessionSummaryDto>>.Forbidden();

        var (page, size) = PagedResult<AttendanceSessionSummaryDto>.Normalize(pageNumber, pageSize);

        var query = _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled);

        query = ApplySessionRoleScope(query);

        if (groupId.HasValue)
            query = query.Where(s => s.GroupId == groupId.Value);

        if (fromDateCairo.HasValue)
        {
            var fromUtc = CairoTimeConverter.ToUtc(fromDateCairo.Value.Date);
            query = query.Where(s => s.StartAtUtc >= fromUtc);
        }

        if (toDateCairo.HasValue)
        {
            var toUtcExclusive = CairoTimeConverter.ToUtc(toDateCairo.Value.Date.AddDays(1));
            query = query.Where(s => s.StartAtUtc < toUtcExclusive);
        }

        var totalCount = await query.CountAsync(ct);

        var sessions = await query
            .OrderByDescending(s => s.StartAtUtc)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(s => new
            {
                s.Id,
                s.GroupId,
                GroupName = s.Group.Name,
                CourseName = s.Group.Course.Name,
                TeacherName = s.Group.Teacher.FullName,
                RoomName = s.Room != null ? s.Room.Name : null,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status
            })
            .ToListAsync(ct);

        var sessionIds = sessions.Select(s => s.Id).ToList();
        var groupIds = sessions.Select(s => s.GroupId).Distinct().ToList();

        var enrolledByGroup = await _db.Enrollments.AsNoTracking()
            .Where(e => groupIds.Contains(e.GroupId) && e.Status == EnrollmentStatus.Active)
            .GroupBy(e => e.GroupId)
            .Select(g => new { GroupId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.GroupId, x => x.Count, ct);

        var attCounts = await _db.Attendances.AsNoTracking()
            .Where(a => sessionIds.Contains(a.SessionId))
            .GroupBy(a => new { a.SessionId, a.Status })
            .Select(g => new { g.Key.SessionId, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        var items = sessions.Select(s =>
        {
            var forSession = attCounts.Where(c => c.SessionId == s.Id).ToList();
            return new AttendanceSessionSummaryDto(
                s.Id,
                s.GroupId,
                s.GroupName,
                s.CourseName,
                s.TeacherName,
                s.RoomName,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status,
                enrolledByGroup.GetValueOrDefault(s.GroupId, 0),
                forSession.FirstOrDefault(x => x.Status == AttendanceStatus.Present)?.Count ?? 0,
                forSession.FirstOrDefault(x => x.Status == AttendanceStatus.Absent)?.Count ?? 0,
                forSession.FirstOrDefault(x => x.Status == AttendanceStatus.Late)?.Count ?? 0,
                forSession.FirstOrDefault(x => x.Status == AttendanceStatus.Excused)?.Count ?? 0);
        }).ToList();

        return ServiceResult<PagedResult<AttendanceSessionSummaryDto>>.Success(new PagedResult<AttendanceSessionSummaryDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        });
    }

    public async Task<ServiceResult<AttendanceSheetDto>> GetAttendanceSheetAsync(int sessionId, CancellationToken ct = default)
    {
        var session = await _db.Sessions.AsNoTracking()
            .Where(s => s.Id == sessionId)
            .Select(s => new
            {
                s.Id,
                s.GroupId,
                GroupName = s.Group.Name,
                CourseName = s.Group.Course.Name,
                s.StartAtUtc,
                s.EndAtUtc,
                s.Status
            })
            .FirstOrDefaultAsync(ct);

        if (session == null)
            return ServiceResult<AttendanceSheetDto>.NotFound("Session not found.");

        if (!await CanTakeAttendanceForGroupAsync(session.GroupId, ct))
            return ServiceResult<AttendanceSheetDto>.Forbidden();

        var enrolledStudents = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == session.GroupId
                        && e.Status == EnrollmentStatus.Active
                        && !e.Student.IsDeleted)
            .OrderBy(e => e.Student.FullName)
            .Select(e => new { e.StudentId, e.Student.StudentCode, e.Student.FullName })
            .ToListAsync(ct);

        var existingMarks = await _db.Attendances.AsNoTracking()
            .Where(a => a.SessionId == sessionId)
            .ToDictionaryAsync(a => a.StudentId, ct);

        var rows = enrolledStudents.Select(s =>
        {
            existingMarks.TryGetValue(s.StudentId, out var mark);
            return new AttendanceSheetRowDto(
                s.StudentId,
                s.StudentCode,
                s.FullName,
                mark?.Status,
                mark?.CheckedInAt,
                mark?.Notes);
        }).ToList();

        return ServiceResult<AttendanceSheetDto>.Success(new AttendanceSheetDto
        {
            SessionId = session.Id,
            GroupId = session.GroupId,
            GroupName = session.GroupName,
            CourseName = session.CourseName,
            StartAtUtc = session.StartAtUtc,
            EndAtUtc = session.EndAtUtc,
            SessionStatus = session.Status,
            Rows = rows
        });
    }

    public async Task<ServiceResult<int>> SaveManualAttendanceAsync(ManualAttendanceSaveDto dto, CancellationToken ct = default)
    {
        if (dto.Items == null || dto.Items.Count == 0)
            return ServiceResult<int>.Validation("No attendance marks were submitted.");

        var session = await _db.Sessions
            .FirstOrDefaultAsync(s => s.Id == dto.SessionId, ct);

        if (session == null)
            return ServiceResult<int>.NotFound("Session not found.");

        if (!await CanTakeAttendanceForGroupAsync(session.GroupId, ct))
            return ServiceResult<int>.Forbidden();

        if (session.Status == SessionStatus.Cancelled)
            return ServiceResult<int>.Validation("Cannot record attendance for a cancelled session.");

        var distinctStudentIds = dto.Items.Select(i => i.StudentId).Distinct().ToList();
        if (distinctStudentIds.Count != dto.Items.Count)
            return ServiceResult<int>.Validation("Duplicate student entries in attendance submission.");

        // BR-03: Only students actively enrolled in this session's group can be marked
        var activeEnrolledIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == session.GroupId
                        && e.Status == EnrollmentStatus.Active
                        && !e.Student.IsDeleted
                        && distinctStudentIds.Contains(e.StudentId))
            .Select(e => e.StudentId)
            .ToListAsync(ct);

        if (activeEnrolledIds.Count != distinctStudentIds.Count)
            return ServiceResult<int>.Validation("One or more students are not actively enrolled in this group (BR-03).");

        var existingRows = await _db.Attendances
            .Where(a => a.SessionId == session.Id)
            .ToDictionaryAsync(a => a.StudentId, ct);

        var studentNames = await _db.Students.AsNoTracking()
            .Where(s => distinctStudentIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.FullName, ct);

        var parentLinks = await _db.ParentStudents.AsNoTracking()
            .Where(ps => distinctStudentIds.Contains(ps.StudentId))
            .Select(ps => new { ps.StudentId, ParentUserId = ps.Parent.UserId })
            .ToListAsync(ct);

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var now = DateTime.UtcNow;
        var absenceAlertsCount = 0;

        foreach (var item in dto.Items)
        {
            var trimmedNotes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim();

            if (existingRows.TryGetValue(item.StudentId, out var existing))
            {
                var wasAbsent = existing.Status == AttendanceStatus.Absent;
                var changed = existing.Status != item.Status || !string.Equals(existing.Notes, trimmedNotes, StringComparison.Ordinal);

                if (changed)
                {
                    _audit.Stage(
                        "AttendanceUpdated",
                        nameof(Attendance),
                        existing.Id.ToString(),
                        new { Status = existing.Status.ToString(), existing.Notes },
                        new { Status = item.Status.ToString(), Notes = trimmedNotes });

                    existing.Status = item.Status;
                    existing.Notes = trimmedNotes;
                    if ((item.Status == AttendanceStatus.Present || item.Status == AttendanceStatus.Late) && !existing.CheckedInAt.HasValue)
                    {
                        existing.CheckedInAt = now;
                    }
                }

                if (item.Status == AttendanceStatus.Absent && !wasAbsent)
                {
                    absenceAlertsCount += StageParentAbsenceAlerts(item.StudentId, studentNames, parentLinks, session.Id);
                }
            }
            else
            {
                var record = new Attendance
                {
                    SessionId = session.Id,
                    StudentId = item.StudentId,
                    Status = item.Status,
                    Notes = trimmedNotes,
                    CheckedInAt = (item.Status == AttendanceStatus.Present || item.Status == AttendanceStatus.Late) ? now : null
                };
                _db.Attendances.Add(record);

                if (item.Status == AttendanceStatus.Absent)
                {
                    absenceAlertsCount += StageParentAbsenceAlerts(item.StudentId, studentNames, parentLinks, session.Id);
                }
            }
        }

        if (session.Status is SessionStatus.Scheduled or SessionStatus.Rescheduled)
        {
            session.Status = SessionStatus.Held;
        }

        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        _logger.LogInformation(
            "Saved attendance for Session {SessionId} ({Count} marks, {Alerts} parent absence alerts staged).",
            session.Id, dto.Items.Count, absenceAlertsCount);

        return ServiceResult<int>.Success(absenceAlertsCount);
    }

    public async Task<ServiceResult<QrCheckInOutcomeDto>> CheckInByQrAsync(
        int sessionId,
        string qrTokenOrCode,
        CancellationToken ct = default)
    {
        var session = await _db.Sessions
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct);

        if (session == null)
            return ServiceResult<QrCheckInOutcomeDto>.NotFound("Session not found.");

        if (!await CanTakeAttendanceForGroupAsync(session.GroupId, ct))
            return ServiceResult<QrCheckInOutcomeDto>.Forbidden();

        if (session.Status == SessionStatus.Cancelled)
        {
            return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
                "SessionUnavailable",
                null,
                null,
                null,
                "Cannot check in to a cancelled session."));
        }

        var token = (qrTokenOrCode ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(token))
        {
            return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
                "InvalidQr",
                null,
                null,
                null,
                "QR token is empty."));
        }

        var student = await _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted && (s.QrToken == token || s.StudentCode == token))
            .Select(s => new { s.Id, s.FullName })
            .FirstOrDefaultAsync(ct);

        if (student == null)
        {
            return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
                "InvalidQr",
                null,
                null,
                null,
                "Invalid or unrecognized student QR code."));
        }

        // BR-03: Student must be actively enrolled in this session's group
        var isEnrolled = await _db.Enrollments.AsNoTracking()
            .AnyAsync(e => e.GroupId == session.GroupId
                        && e.StudentId == student.Id
                        && e.Status == EnrollmentStatus.Active, ct);

        if (!isEnrolled)
        {
            return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
                "NotEnrolled",
                student.FullName,
                null,
                null,
                $"{student.FullName} is not actively enrolled in this session's group."));
        }

        // BR-03: Idempotent upsert check - mark Present at most once per (StudentId, SessionId)
        var existing = await _db.Attendances.AsNoTracking()
            .Where(a => a.SessionId == session.Id && a.StudentId == student.Id)
            .Select(a => new { a.Status, a.CheckedInAt })
            .FirstOrDefaultAsync(ct);

        if (existing != null)
        {
            return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
                "AlreadyCheckedIn",
                student.FullName,
                existing.Status,
                existing.CheckedInAt,
                $"{student.FullName} is already marked ({existing.Status})."));
        }

        var now = DateTime.UtcNow;
        _db.Attendances.Add(new Attendance
        {
            SessionId = session.Id,
            StudentId = student.Id,
            Status = AttendanceStatus.Present,
            CheckedInAt = now
        });

        if (session.Status is SessionStatus.Scheduled or SessionStatus.Rescheduled)
        {
            session.Status = SessionStatus.Held;
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("QR check-in recorded Present for Student {StudentId} in Session {SessionId}.", student.Id, session.Id);

        return ServiceResult<QrCheckInOutcomeDto>.Success(new QrCheckInOutcomeDto(
            "CheckedIn",
            student.FullName,
            AttendanceStatus.Present,
            now,
            $"{student.FullName} checked in successfully."));
    }

    public async Task<ServiceResult<PagedResult<AttendanceHistoryRowDto>>> GetHistoryPagedAsync(
        int? groupId,
        int? studentId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var accessCheck = await ValidateHistoryAccessAsync(groupId, studentId, ct);
        if (!accessCheck.Succeeded)
            return ServiceResult<PagedResult<AttendanceHistoryRowDto>>.Fail(accessCheck.FailureKind, accessCheck.ErrorMessage ?? "Access denied.");

        var (page, size) = PagedResult<AttendanceHistoryRowDto>.Normalize(pageNumber, pageSize);

        var query = await BuildScopedAttendanceQueryAsync(groupId, studentId, fromDateCairo, toDateCairo, ct);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.Session.StartAtUtc)
            .ThenBy(a => a.Student.FullName)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(a => new AttendanceHistoryRowDto(
                a.Id,
                a.SessionId,
                a.StudentId,
                a.Student.FullName,
                a.Student.StudentCode,
                a.Session.GroupId,
                a.Session.Group.Name,
                a.Session.StartAtUtc,
                a.Status,
                a.CheckedInAt,
                a.Notes))
            .ToListAsync(ct);

        return ServiceResult<PagedResult<AttendanceHistoryRowDto>>.Success(new PagedResult<AttendanceHistoryRowDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        });
    }

    public async Task<ServiceResult<IReadOnlyList<StudentAttendanceRateDto>>> GetRatesAsync(
        int? groupId,
        int? studentId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        CancellationToken ct = default)
    {
        var accessCheck = await ValidateHistoryAccessAsync(groupId, studentId, ct);
        if (!accessCheck.Succeeded)
            return ServiceResult<IReadOnlyList<StudentAttendanceRateDto>>.Fail(accessCheck.FailureKind, accessCheck.ErrorMessage ?? "Access denied.");

        var query = await BuildScopedAttendanceQueryAsync(groupId, studentId, fromDateCairo, toDateCairo, ct);

        var raw = await query
            .Select(a => new
            {
                a.StudentId,
                StudentName = a.Student.FullName,
                a.Student.StudentCode,
                a.Session.GroupId,
                GroupName = a.Session.Group.Name,
                a.Status
            })
            .ToListAsync(ct);

        var rates = raw
            .GroupBy(x => new { x.StudentId, x.StudentName, x.StudentCode, x.GroupId, x.GroupName })
            .Select(g =>
            {
                var total = g.Count();
                var present = g.Count(x => x.Status == AttendanceStatus.Present);
                var late = g.Count(x => x.Status == AttendanceStatus.Late);
                var absent = g.Count(x => x.Status == AttendanceStatus.Absent);
                var excused = g.Count(x => x.Status == AttendanceStatus.Excused);
                var rate = total > 0 ? Math.Round(((present + late) * 100m) / total, 1) : 0m;

                return new StudentAttendanceRateDto(
                    g.Key.StudentId,
                    g.Key.StudentName,
                    g.Key.StudentCode,
                    g.Key.GroupId,
                    g.Key.GroupName,
                    total,
                    present,
                    late,
                    absent,
                    excused,
                    rate);
            })
            .OrderBy(r => r.AttendanceRatePercent)
            .ThenBy(r => r.StudentName)
            .ToList();

        return ServiceResult<IReadOnlyList<StudentAttendanceRateDto>>.Success(rates);
    }

    public async Task<ServiceResult<PagedResult<AbsenceReportRowDto>>> GetAbsenceReportPagedAsync(
        int? groupId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var accessCheck = await ValidateHistoryAccessAsync(groupId, null, ct);
        if (!accessCheck.Succeeded)
            return ServiceResult<PagedResult<AbsenceReportRowDto>>.Fail(accessCheck.FailureKind, accessCheck.ErrorMessage ?? "Access denied.");

        var (page, size) = PagedResult<AbsenceReportRowDto>.Normalize(pageNumber, pageSize);

        var query = await BuildScopedAttendanceQueryAsync(groupId, null, fromDateCairo, toDateCairo, ct);

        var raw = await query
            .Select(a => new
            {
                a.StudentId,
                StudentName = a.Student.FullName,
                a.Student.StudentCode,
                a.Session.GroupId,
                GroupName = a.Session.Group.Name,
                a.Session.StartAtUtc,
                a.Status
            })
            .ToListAsync(ct);

        var studentIds = raw.Select(r => r.StudentId).Distinct().ToList();
        var parentPhones = await _db.ParentStudents.AsNoTracking()
            .Where(ps => studentIds.Contains(ps.StudentId))
            .Select(ps => new { ps.StudentId, ps.Parent.Phone })
            .ToListAsync(ct);

        var allRows = raw
            .GroupBy(x => new { x.StudentId, x.StudentName, x.StudentCode, x.GroupId, x.GroupName })
            .Select(g =>
            {
                var ordered = g.OrderByDescending(x => x.StartAtUtc).ToList();
                var absentCount = ordered.Count(x => x.Status == AttendanceStatus.Absent);
                if (absentCount == 0) return null;

                var consecutive = 0;
                foreach (var item in ordered)
                {
                    if (item.Status == AttendanceStatus.Absent) consecutive++;
                    else break;
                }

                var total = ordered.Count;
                var attended = ordered.Count(x => x.Status == AttendanceStatus.Present || x.Status == AttendanceStatus.Late);
                var rate = total > 0 ? Math.Round((attended * 100m) / total, 1) : 0m;
                var lastAbsent = ordered.FirstOrDefault(x => x.Status == AttendanceStatus.Absent)?.StartAtUtc;
                var phone = parentPhones.FirstOrDefault(p => p.StudentId == g.Key.StudentId)?.Phone;

                return new AbsenceReportRowDto(
                    g.Key.StudentId,
                    g.Key.StudentName,
                    g.Key.StudentCode,
                    g.Key.GroupId,
                    g.Key.GroupName,
                    absentCount,
                    consecutive,
                    total,
                    rate,
                    lastAbsent,
                    phone);
            })
            .Where(r => r != null)
            .Select(r => r!)
            .OrderByDescending(r => r.ConsecutiveAbsences)
            .ThenByDescending(r => r.AbsentCount)
            .ToList();

        var totalCount = allRows.Count;
        var pageItems = allRows.Skip((page - 1) * size).Take(size).ToList();

        return ServiceResult<PagedResult<AbsenceReportRowDto>>.Success(new PagedResult<AbsenceReportRowDto>
        {
            Items = pageItems,
            PageNumber = page,
            PageSize = size,
            TotalCount = totalCount
        });
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return Array.Empty<LookupOptionDto>();

        var query = _db.Groups.AsNoTracking().Where(g => g.IsActive);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            query = query.Where(g => g.TeacherId == _currentUser.TeacherId.Value);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(g => g.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            var childIds = await _db.ParentStudents.AsNoTracking()
                .Where(ps => ps.ParentId == pid)
                .Select(ps => ps.StudentId)
                .ToListAsync(ct);
            query = query.Where(g => g.Enrollments.Any(e => childIds.Contains(e.StudentId) && e.Status == EnrollmentStatus.Active));
        }

        return await query
            .OrderBy(g => g.Name)
            .Select(g => new LookupOptionDto(g.Id, $"{g.Name} ({g.Course.Name})"))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetCheckInSessionOptionsAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated) return Array.Empty<LookupOptionDto>();
        if (_currentUser.IsInRole(nameof(RoleName.Student)) || _currentUser.IsInRole(nameof(RoleName.Parent)))
            return Array.Empty<LookupOptionDto>();

        if (_currentUser.IsInRole(nameof(RoleName.Assistant))
            && !await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct))
        {
            return Array.Empty<LookupOptionDto>();
        }

        var query = _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            query = query.Where(s => s.Group.TeacherId == _currentUser.TeacherId.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.StartAtUtc)
            .Take(50)
            .Select(s => new { s.Id, GroupName = s.Group.Name, s.StartAtUtc })
            .ToListAsync(ct);

        return rows
            .Select(r => new LookupOptionDto(r.Id, $"{r.GroupName} — {CairoTimeConverter.ToCairo(r.StartAtUtc):yyyy-MM-dd HH:mm}"))
            .ToList();
    }

    private int StageParentAbsenceAlerts(
        int studentId,
        Dictionary<int, string> studentNames,
        IEnumerable<dynamic> parentLinks,
        int sessionId)
    {
        var studentName = studentNames.GetValueOrDefault(studentId, "Student");
        var count = 0;

        foreach (var link in parentLinks.Where(l => (int)l.StudentId == studentId))
        {
            string parentUserId = link.ParentUserId;
            if (string.IsNullOrWhiteSpace(parentUserId)) continue;

            // TODO(T3.1): send SMTP email via IEmailSender and provide wa.me WhatsApp link for absence
            _notifications.StageInApp(
                parentUserId,
                $"تنبيه غياب / Absence Alert: {studentName}",
                $"تم تسجيل غياب الطالب {studentName} في الحصة رقم #{sessionId}. / {studentName} was marked Absent.",
                NotificationType.Absence,
                $"/Parent/Progress?studentId={studentId}");
            count++;
        }

        return count;
    }

    private async Task<bool> CanTakeAttendanceForGroupAsync(int groupId, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated) return false;
        if (_currentUser.IsInRole(nameof(RoleName.Admin))) return true;

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
            return await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)))
            return await _ownership.CanAccessGroupAsync(groupId, ct);

        return false;
    }

    private async Task<ServiceResult> ValidateHistoryAccessAsync(int? groupId, int? studentId, CancellationToken ct)
    {
        if (!_currentUser.IsAuthenticated)
            return ServiceResult.Forbidden();

        if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            var allowed = await _ownership.HasAssistantPermissionAsync("CanTakeAttendance", ct)
                || await _ownership.HasAssistantPermissionAsync("CanViewReports", ct)
                || await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct);
            if (!allowed)
                return ServiceResult.Forbidden();
        }

        if (groupId.HasValue && !await _ownership.CanAccessGroupAsync(groupId.Value, ct))
            return ServiceResult.Forbidden();

        if (studentId.HasValue && !await _ownership.CanAccessStudentAsync(studentId.Value, ct))
            return ServiceResult.Forbidden();

        return ServiceResult.Success();
    }

    private IQueryable<Session> ApplySessionRoleScope(IQueryable<Session> query)
    {
        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            return query.Where(s => s.Group.TeacherId == tid);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            return query.Where(s => s.Group.Enrollments.Any(e => e.StudentId == sid && e.Status == EnrollmentStatus.Active));
        }

        if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            return query.Where(s => s.Group.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active
                && _db.ParentStudents.Any(ps => ps.ParentId == pid && ps.StudentId == e.StudentId)));
        }

        return query;
    }

    private async Task<IQueryable<Attendance>> BuildScopedAttendanceQueryAsync(
        int? groupId,
        int? studentId,
        DateTime? fromDateCairo,
        DateTime? toDateCairo,
        CancellationToken ct)
    {
        var query = _db.Attendances.AsNoTracking().Where(a => !a.Student.IsDeleted);

        if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var tid = _currentUser.TeacherId.Value;
            query = query.Where(a => a.Session.Group.TeacherId == tid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var sid = _currentUser.StudentId.Value;
            query = query.Where(a => a.StudentId == sid);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var pid = _currentUser.ParentId.Value;
            var childIds = await _db.ParentStudents.AsNoTracking()
                .Where(ps => ps.ParentId == pid)
                .Select(ps => ps.StudentId)
                .ToListAsync(ct);
            query = query.Where(a => childIds.Contains(a.StudentId));
        }

        if (groupId.HasValue)
            query = query.Where(a => a.Session.GroupId == groupId.Value);

        if (studentId.HasValue)
            query = query.Where(a => a.StudentId == studentId.Value);

        if (fromDateCairo.HasValue)
        {
            var fromUtc = CairoTimeConverter.ToUtc(fromDateCairo.Value.Date);
            query = query.Where(a => a.Session.StartAtUtc >= fromUtc);
        }

        if (toDateCairo.HasValue)
        {
            var toUtcExclusive = CairoTimeConverter.ToUtc(toDateCairo.Value.Date.AddDays(1));
            query = query.Where(a => a.Session.StartAtUtc < toUtcExclusive);
        }

        return query;
    }
}
