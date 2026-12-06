using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class ConflictChecker : IConflictChecker
{
    private readonly ApplicationDbContext _db;

    public ConflictChecker(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ConflictResultDto> HasScheduleConflictAsync(
        int teacherId,
        int roomId,
        int termId,
        DayOfWeek day,
        TimeSpan startTime,
        TimeSpan endTime,
        int? excludeScheduleId = null,
        int? groupId = null,
        CancellationToken ct = default)
    {
        var conflicts = new List<ConflictItemDto>();

        var term = await _db.AcademicTerms.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == termId, ct);

        if (term == null)
        {
            return ConflictResultDto.From(new[]
            {
                new ConflictItemDto("Validation", "Term", "Academic term not found.")
            });
        }

        var termStart = term.StartDate.Date;
        var termEnd = term.EndDate.Date;

        var candidateSchedules = await _db.GroupSchedules.AsNoTracking()
            .Where(gs => gs.IsActive
                      && gs.Group.IsActive
                      && gs.DayOfWeek == day
                      && (!excludeScheduleId.HasValue || gs.Id != excludeScheduleId.Value)
                      && gs.Term.StartDate <= term.EndDate
                      && gs.Term.EndDate >= term.StartDate
                      && gs.StartTime < endTime
                      && gs.EndTime > startTime)
            .Select(gs => new
            {
                gs.Id,
                gs.GroupId,
                GroupName = gs.Group.Name,
                gs.Group.TeacherId,
                TeacherName = gs.Group.Teacher.FullName,
                gs.RoomId,
                RoomName = gs.Room.Name,
                gs.StartTime,
                gs.EndTime
            })
            .ToListAsync(ct);

        foreach (var sch in candidateSchedules)
        {
            var slotText = $"{day} {sch.StartTime:hh\\:mm}-{sch.EndTime:hh\\:mm}";
            if (sch.TeacherId == teacherId)
            {
                conflicts.Add(new ConflictItemDto(
                    "Teacher",
                    sch.TeacherName,
                    $"Teacher '{sch.TeacherName}' already teaches '{sch.GroupName}' on {slotText}.",
                    sch.GroupId));
            }

            if (sch.RoomId == roomId)
            {
                conflicts.Add(new ConflictItemDto(
                    "Room",
                    sch.RoomName,
                    $"Room '{sch.RoomName}' is already booked for '{sch.GroupName}' on {slotText}.",
                    sch.GroupId));
            }
        }

        // Also check individual non-cancelled sessions (e.g., makeup or rescheduled) within term window
        var windowStartUtc = CairoTimeConverter.ToUtc(termStart, TimeSpan.Zero);
        var windowEndUtc = CairoTimeConverter.ToUtc(termEnd.AddDays(1), TimeSpan.Zero);

        var candidateSessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled
                     && s.StartAtUtc < windowEndUtc
                     && s.EndAtUtc > windowStartUtc
                     && (!excludeScheduleId.HasValue || s.GroupScheduleId != excludeScheduleId.Value)
                     && (s.RoomId == roomId || s.Group.TeacherId == teacherId))
            .Select(s => new
            {
                s.Id,
                s.GroupId,
                GroupName = s.Group.Name,
                s.Group.TeacherId,
                TeacherName = s.Group.Teacher.FullName,
                s.RoomId,
                RoomName = s.Room != null ? s.Room.Name : "",
                s.StartAtUtc,
                s.EndAtUtc
            })
            .ToListAsync(ct);

        foreach (var sess in candidateSessions)
        {
            var cairoStart = CairoTimeConverter.ToCairo(sess.StartAtUtc);
            var cairoEnd = CairoTimeConverter.ToCairo(sess.EndAtUtc);
            if (cairoStart.DayOfWeek != day) continue;

            var sStart = cairoStart.TimeOfDay;
            var sEnd = cairoEnd.TimeOfDay;
            if (sStart >= endTime || sEnd <= startTime) continue;

            if (sess.TeacherId == teacherId && !conflicts.Any(c => c.ConflictType == "Teacher" && c.ConflictingGroupId == sess.GroupId))
            {
                conflicts.Add(new ConflictItemDto(
                    "Teacher",
                    sess.TeacherName,
                    $"Teacher '{sess.TeacherName}' has session for '{sess.GroupName}' on {cairoStart:yyyy-MM-dd HH:mm}-{cairoEnd:HH:mm}.",
                    sess.GroupId,
                    sess.Id));
            }

            if (sess.RoomId == roomId && !conflicts.Any(c => c.ConflictType == "Room" && c.ConflictingGroupId == sess.GroupId))
            {
                conflicts.Add(new ConflictItemDto(
                    "Room",
                    sess.RoomName,
                    $"Room '{sess.RoomName}' has session for '{sess.GroupName}' on {cairoStart:yyyy-MM-dd HH:mm}-{cairoEnd:HH:mm}.",
                    sess.GroupId,
                    sess.Id));
            }
        }

        // If adding a schedule to an existing group with active students, check enrolled student conflicts too
        if (groupId.HasValue)
        {
            var enrolledStudentIds = await _db.Enrollments.AsNoTracking()
                .Where(e => e.GroupId == groupId.Value && e.Status == EnrollmentStatus.Active)
                .Select(e => e.StudentId)
                .ToListAsync(ct);

            if (enrolledStudentIds.Count > 0)
            {
                var studentOverlaps = await _db.Enrollments.AsNoTracking()
                    .Where(e => enrolledStudentIds.Contains(e.StudentId)
                             && e.Status == EnrollmentStatus.Active
                             && e.GroupId != groupId.Value
                             && e.Group.Schedules.Any(gs => gs.IsActive
                                                         && gs.DayOfWeek == day
                                                         && gs.Term.StartDate <= term.EndDate
                                                         && gs.Term.EndDate >= term.StartDate
                                                         && gs.StartTime < endTime
                                                         && gs.EndTime > startTime))
                    .Select(e => new
                    {
                        e.Student.FullName,
                        e.GroupId,
                        GroupName = e.Group.Name
                    })
                    .Distinct()
                    .ToListAsync(ct);

                foreach (var ov in studentOverlaps)
                {
                    conflicts.Add(new ConflictItemDto(
                        "Student",
                        ov.FullName,
                        $"Enrolled student '{ov.FullName}' has an overlapping schedule in '{ov.GroupName}' on {day}.",
                        ov.GroupId));
                }
            }
        }

        return ConflictResultDto.From(conflicts);
    }

    public async Task<ConflictResultDto> HasStudentConflictAsync(
        int studentId,
        int groupId,
        int? excludeGroupId = null,
        CancellationToken ct = default)
    {
        var conflicts = new List<ConflictItemDto>();

        var targetSchedules = await _db.GroupSchedules.AsNoTracking()
            .Where(gs => gs.GroupId == groupId && gs.IsActive)
            .Select(gs => new
            {
                gs.DayOfWeek,
                gs.StartTime,
                gs.EndTime,
                gs.Term.StartDate,
                gs.Term.EndDate
            })
            .ToListAsync(ct);

        var otherActiveEnrollments = await _db.Enrollments.AsNoTracking()
            .Where(e => e.StudentId == studentId
                     && e.Status == EnrollmentStatus.Active
                     && e.GroupId != groupId
                     && (!excludeGroupId.HasValue || e.GroupId != excludeGroupId.Value)
                     && e.Group.IsActive)
            .Select(e => new
            {
                e.GroupId,
                GroupName = e.Group.Name,
                Schedules = e.Group.Schedules
                    .Where(gs => gs.IsActive)
                    .Select(gs => new
                    {
                        gs.DayOfWeek,
                        gs.StartTime,
                        gs.EndTime,
                        gs.Term.StartDate,
                        gs.Term.EndDate
                    })
                    .ToList()
            })
            .ToListAsync(ct);

        foreach (var target in targetSchedules)
        {
            foreach (var other in otherActiveEnrollments)
            {
                foreach (var os in other.Schedules)
                {
                    if (os.DayOfWeek == target.DayOfWeek
                        && os.StartDate <= target.EndDate
                        && os.EndDate >= target.StartDate
                        && os.StartTime < target.EndTime
                        && os.EndTime > target.StartTime)
                    {
                        conflicts.Add(new ConflictItemDto(
                            "Student",
                            other.GroupName,
                            $"Student schedule conflicts with '{other.GroupName}' on {os.DayOfWeek} {os.StartTime:hh\\:mm}-{os.EndTime:hh\\:mm}.",
                            other.GroupId));
                    }
                }
            }
        }

        // Also compare non-cancelled upcoming/scheduled sessions directly in UTC (catches makeup/rescheduled sessions)
        var targetSessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.GroupId == groupId && s.Status != SessionStatus.Cancelled)
            .Select(s => new { s.Id, s.StartAtUtc, s.EndAtUtc })
            .ToListAsync(ct);

        if (targetSessions.Count > 0 && otherActiveEnrollments.Count > 0)
        {
            var otherGroupIds = otherActiveEnrollments.Select(o => o.GroupId).ToList();
            var otherSessions = await _db.Sessions.AsNoTracking()
                .Where(s => otherGroupIds.Contains(s.GroupId) && s.Status != SessionStatus.Cancelled)
                .Select(s => new
                {
                    s.Id,
                    s.GroupId,
                    GroupName = s.Group.Name,
                    s.StartAtUtc,
                    s.EndAtUtc
                })
                .ToListAsync(ct);

            foreach (var ts in targetSessions)
            {
                foreach (var os in otherSessions)
                {
                    if (os.StartAtUtc < ts.EndAtUtc && os.EndAtUtc > ts.StartAtUtc
                        && !conflicts.Any(c => c.ConflictingGroupId == os.GroupId))
                    {
                        var cairoStart = CairoTimeConverter.ToCairo(os.StartAtUtc);
                        var cairoEnd = CairoTimeConverter.ToCairo(os.EndAtUtc);
                        conflicts.Add(new ConflictItemDto(
                            "Student",
                            os.GroupName,
                            $"Student session overlaps with '{os.GroupName}' on {cairoStart:yyyy-MM-dd HH:mm}-{cairoEnd:HH:mm}.",
                            os.GroupId,
                            os.Id));
                    }
                }
            }
        }

        return ConflictResultDto.From(conflicts);
    }

    public async Task<ConflictResultDto> HasSessionConflictAsync(
        int groupId,
        int roomId,
        DateTime startAtUtc,
        DateTime endAtUtc,
        int? excludeSessionId = null,
        CancellationToken ct = default)
    {
        var conflicts = new List<ConflictItemDto>();

        var groupInfo = await _db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => new { g.TeacherId, TeacherName = g.Teacher.FullName })
            .FirstOrDefaultAsync(ct);

        if (groupInfo == null)
        {
            return ConflictResultDto.From(new[]
            {
                new ConflictItemDto("Validation", "Group", "Group not found.")
            });
        }

        var overlappingSessions = await _db.Sessions.AsNoTracking()
            .Where(s => s.Status != SessionStatus.Cancelled
                     && (!excludeSessionId.HasValue || s.Id != excludeSessionId.Value)
                     && s.StartAtUtc < endAtUtc
                     && s.EndAtUtc > startAtUtc)
            .Select(s => new
            {
                s.Id,
                s.GroupId,
                GroupName = s.Group.Name,
                s.Group.TeacherId,
                TeacherName = s.Group.Teacher.FullName,
                s.RoomId,
                RoomName = s.Room != null ? s.Room.Name : "",
                s.StartAtUtc,
                s.EndAtUtc
            })
            .ToListAsync(ct);

        foreach (var s in overlappingSessions)
        {
            var cairoStart = CairoTimeConverter.ToCairo(s.StartAtUtc);
            var cairoEnd = CairoTimeConverter.ToCairo(s.EndAtUtc);

            if (s.RoomId == roomId)
            {
                conflicts.Add(new ConflictItemDto(
                    "Room",
                    s.RoomName,
                    $"Room '{s.RoomName}' is occupied by '{s.GroupName}' on {cairoStart:yyyy-MM-dd HH:mm}-{cairoEnd:HH:mm}.",
                    s.GroupId,
                    s.Id));
            }

            if (s.TeacherId == groupInfo.TeacherId)
            {
                conflicts.Add(new ConflictItemDto(
                    "Teacher",
                    s.TeacherName,
                    $"Teacher '{s.TeacherName}' has '{s.GroupName}' on {cairoStart:yyyy-MM-dd HH:mm}-{cairoEnd:HH:mm}.",
                    s.GroupId,
                    s.Id));
            }
        }

        // Check active enrolled students of target group against overlapping sessions in their other groups
        var studentIds = await _db.Enrollments.AsNoTracking()
            .Where(e => e.GroupId == groupId && e.Status == EnrollmentStatus.Active)
            .Select(e => e.StudentId)
            .ToListAsync(ct);

        if (studentIds.Count > 0 && overlappingSessions.Count > 0)
        {
            var overlappingGroupIds = overlappingSessions
                .Where(s => s.GroupId != groupId)
                .Select(s => s.GroupId)
                .Distinct()
                .ToList();

            if (overlappingGroupIds.Count > 0)
            {
                var studentConflicts = await _db.Enrollments.AsNoTracking()
                    .Where(e => studentIds.Contains(e.StudentId)
                             && e.Status == EnrollmentStatus.Active
                             && overlappingGroupIds.Contains(e.GroupId))
                    .Select(e => new
                    {
                        StudentName = e.Student.FullName,
                        e.GroupId,
                        GroupName = e.Group.Name
                    })
                    .Distinct()
                    .ToListAsync(ct);

                foreach (var sc in studentConflicts)
                {
                    conflicts.Add(new ConflictItemDto(
                        "Student",
                        sc.StudentName,
                        $"Student '{sc.StudentName}' has another session in '{sc.GroupName}' at that time.",
                        sc.GroupId));
                }
            }
        }

        return ConflictResultDto.From(conflicts);
    }
}
