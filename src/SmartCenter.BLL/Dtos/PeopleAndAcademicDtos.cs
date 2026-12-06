using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ Conflict Detection (IConflictChecker — BR-02) ═══════════

public record ConflictItemDto(
    string ConflictType,
    string ConflictingEntityName,
    string Details,
    int? ConflictingGroupId = null,
    int? ConflictingSessionId = null);

public class ConflictResultDto
{
    public bool HasConflict => Conflicts.Count > 0;
    public IReadOnlyList<ConflictItemDto> Conflicts { get; init; } = Array.Empty<ConflictItemDto>();
    public string Summary => string.Join(" | ", Conflicts.Select(c => c.Details));

    public static ConflictResultDto None() => new();

    public static ConflictResultDto From(IReadOnlyList<ConflictItemDto> conflicts) =>
        new() { Conflicts = conflicts };
}

// ═══════════ Students (FR5, FR8) ═══════════

public record StudentListItemDto(
    int Id,
    string UserId,
    string FullName,
    string Email,
    string? Phone,
    string? GradeLevel,
    string StudentCode,
    string? PhotoPath,
    bool IsActive,
    bool IsDeleted,
    int ActiveGroupCount,
    int ParentCount);

public record StudentParentLinkDto(
    int ParentId,
    string ParentName,
    string Phone,
    string Email,
    string Relationship);

public record StudentEnrollmentSummaryDto(
    int EnrollmentId,
    int GroupId,
    string GroupName,
    string CourseName,
    string TeacherName,
    EnrollmentStatus Status,
    DateTime EnrolledAt);

public class StudentDetailDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? GradeLevel { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string QrToken { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public bool IsActive { get; set; }
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<StudentParentLinkDto> Parents { get; set; } = Array.Empty<StudentParentLinkDto>();
    public IReadOnlyList<StudentEnrollmentSummaryDto> Enrollments { get; set; } = Array.Empty<StudentEnrollmentSummaryDto>();
}

public class StudentQrCardDto
{
    public int StudentId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string? GradeLevel { get; set; }
    public string? PhotoPath { get; set; }
    public string QrToken { get; set; } = string.Empty;
    public string QrPngBase64 { get; set; } = string.Empty;
    public string CenterName { get; set; } = string.Empty;
}

public class StudentCreateDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? GradeLevel { get; set; }
    public string? StudentCode { get; set; }
    public string? PhotoPath { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class StudentUpdateDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? GradeLevel { get; set; }
    public string? StudentCode { get; set; }
    public string? PhotoPath { get; set; }
}

public record StudentImportRowErrorDto(int RowNumber, string Identifier, string Error);

public class StudentImportResultDto
{
    public int TotalRows { get; set; }
    public int ImportedCount { get; set; }
    public int SkippedCount { get; set; }
    public IReadOnlyList<StudentImportRowErrorDto> RowErrors { get; set; } = Array.Empty<StudentImportRowErrorDto>();
}

// ═══════════ Parents (FR6) ═══════════

public record ParentListItemDto(
    int Id,
    string UserId,
    string FullName,
    string Phone,
    string Email,
    string? Address,
    bool IsActive,
    int LinkedChildrenCount);

public record ParentLinkedStudentDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    string? GradeLevel,
    string Relationship);

public class ParentDetailDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }
    public bool IsActive { get; set; }
    public IReadOnlyList<ParentLinkedStudentDto> Children { get; set; } = Array.Empty<ParentLinkedStudentDto>();
}

public class ParentCreateDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class ParentUpdateDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Address { get; set; }
}

// ═══════════ Teachers & Assistants (FR7) ═══════════

public record TeacherListItemDto(
    int Id,
    string UserId,
    string FullName,
    string Email,
    string? Phone,
    string? Specialization,
    bool IsActive,
    int ActiveGroupCount);

public record TeacherGroupSummaryDto(
    int GroupId,
    string GroupName,
    string CourseName,
    int Capacity,
    int ActiveStudentsCount,
    bool IsActive);

public class TeacherDetailDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Specialization { get; set; }
    public bool IsActive { get; set; }
    public IReadOnlyList<TeacherGroupSummaryDto> Groups { get; set; } = Array.Empty<TeacherGroupSummaryDto>();
}

public class TeacherCreateDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Specialization { get; set; }
    public string Password { get; set; } = string.Empty;
}

public class TeacherUpdateDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Specialization { get; set; }
    public bool IsActive { get; set; }
}

public record AssistantListItemDto(
    int Id,
    string UserId,
    string FullName,
    string Email,
    string? Phone,
    bool IsActive,
    bool CanTakeAttendance,
    bool CanRecordPayments,
    bool CanViewStudents,
    bool CanManageSchedule,
    bool CanViewReports);

public class AssistantCreateDto
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string Password { get; set; } = string.Empty;
    public bool CanTakeAttendance { get; set; } = true;
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; } = true;
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

public class AssistantUpdateDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public bool IsActive { get; set; } = true;
    public bool CanTakeAttendance { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; }
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

// ═══════════ Academic Terms, Courses, Rooms (FR9, FR10, FR11) ═══════════

public record AcademicTermDto(
    int Id,
    string Name,
    string AcademicYear,
    DateTime StartDate,
    DateTime EndDate,
    bool IsCurrent,
    int ScheduleCount);

public class AcademicTermFormDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }
}

public record CourseDto(
    int Id,
    string Name,
    string? Code,
    string? Description,
    string? GradeLevel,
    int GroupCount);

public class CourseFormDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Description { get; set; }
    public string? GradeLevel { get; set; }
}

public record RoomDto(
    int Id,
    string Name,
    int Capacity,
    bool IsActive);

public class RoomFormDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool IsActive { get; set; } = true;
}

// ═══════════ Groups, Schedules, Enrollments, Waitlist (FR10, FR12, FR14) ═══════════

public record GroupListItemDto(
    int Id,
    string Name,
    int CourseId,
    string CourseName,
    int TeacherId,
    string TeacherName,
    int Capacity,
    int ActiveEnrollmentsCount,
    int WaitlistCount,
    string? Level,
    bool IsActive);

public record GroupScheduleDto(
    int Id,
    int GroupId,
    int RoomId,
    string RoomName,
    int TermId,
    string TermName,
    DayOfWeek DayOfWeek,
    TimeSpan StartTime,
    TimeSpan EndTime,
    bool IsActive);

public record GroupEnrollmentDto(
    int EnrollmentId,
    int StudentId,
    string StudentName,
    string StudentCode,
    string? Phone,
    EnrollmentStatus Status,
    DateTime EnrolledAt);

public record GroupWaitlistDto(
    int WaitlistEntryId,
    int StudentId,
    string StudentName,
    string StudentCode,
    int Position,
    WaitlistStatus Status,
    DateTime RequestedAt);

public record GroupSessionSummaryDto(
    int Id,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    string? RoomName,
    SessionStatus Status,
    bool IsMakeup);

public class GroupDetailDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public int TeacherId { get; set; }
    public string TeacherName { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public int ActiveEnrollmentsCount { get; set; }
    public string? Level { get; set; }
    public bool IsActive { get; set; }
    public IReadOnlyList<GroupScheduleDto> Schedules { get; set; } = Array.Empty<GroupScheduleDto>();
    public IReadOnlyList<GroupEnrollmentDto> Enrollments { get; set; } = Array.Empty<GroupEnrollmentDto>();
    public IReadOnlyList<GroupWaitlistDto> Waitlist { get; set; } = Array.Empty<GroupWaitlistDto>();
    public IReadOnlyList<GroupSessionSummaryDto> UpcomingSessions { get; set; } = Array.Empty<GroupSessionSummaryDto>();
}

public class GroupFormDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public int TeacherId { get; set; }
    public int Capacity { get; set; }
    public string? Level { get; set; }
    public bool IsActive { get; set; } = true;
}

public class GroupScheduleCreateDto
{
    public int GroupId { get; set; }
    public int RoomId { get; set; }
    public int TermId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
}

public record GroupScheduleCreatedDto(int ScheduleId, int GeneratedSessionsCount);

public record EnrollmentOutcomeDto(
    bool Enrolled,
    bool Waitlisted,
    int? WaitlistPosition,
    int? PromotedStudentId = null);

// ═══════════ Sessions & Weekly Calendar (FR13, FR15) ═══════════

public record SessionListItemDto(
    int Id,
    int GroupId,
    string GroupName,
    string CourseName,
    int TeacherId,
    string TeacherName,
    int? RoomId,
    string? RoomName,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    SessionStatus Status,
    bool IsMakeup,
    int? OriginalSessionId,
    string? Notes);

public class SessionRescheduleDto
{
    public int SessionId { get; set; }
    public int RoomId { get; set; }
    public DateTime CairoDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Notes { get; set; }
}

public class SessionMakeupDto
{
    public int GroupId { get; set; }
    public int RoomId { get; set; }
    public DateTime CairoDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public int? OriginalSessionId { get; set; }
    public bool CancelOriginalSession { get; set; } = true;
    public string? Notes { get; set; }
}

public record CalendarSessionItemDto(
    int SessionId,
    int GroupId,
    string GroupName,
    string CourseName,
    string TeacherName,
    string RoomName,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    int SaturdayWeekDayIndex,
    SessionStatus Status,
    bool IsMakeup);

public class WeeklyCalendarDto
{
    public DateTime WeekStartCairo { get; set; }
    public DateTime WeekEndCairo { get; set; }
    public IReadOnlyList<CalendarSessionItemDto> Sessions { get; set; } = Array.Empty<CalendarSessionItemDto>();
    public IReadOnlyList<ConflictItemDto> DetectedConflicts { get; set; } = Array.Empty<ConflictItemDto>();
    public bool HasAnyConflicts => DetectedConflicts.Count > 0;
}

public record LookupOptionDto(int Id, string Label);
