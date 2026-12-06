using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: IN-PROGRESS
// What exists: DTOs for Attendance (manual, QR check-in, history, rates, absence
//              report), Lectures, and Assignments/Submissions/Grading.
// ═══════════════════════════════════════════════════════════════════════════

public record AttendanceSessionSummaryDto(
    int SessionId,
    int GroupId,
    string GroupName,
    string CourseName,
    string TeacherName,
    string? RoomName,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    SessionStatus SessionStatus,
    int EnrolledCount,
    int PresentCount,
    int AbsentCount,
    int LateCount,
    int ExcusedCount);

public record AttendanceSheetRowDto(
    int StudentId,
    string StudentCode,
    string FullName,
    AttendanceStatus? Status,
    DateTime? CheckedInAtUtc,
    string? Notes);

public class AttendanceSheetDto
{
    public int SessionId { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public SessionStatus SessionStatus { get; set; }
    public IReadOnlyList<AttendanceSheetRowDto> Rows { get; set; } = Array.Empty<AttendanceSheetRowDto>();
}

public class AttendanceMarkItemDto
{
    public int StudentId { get; set; }
    public AttendanceStatus Status { get; set; }
    public string? Notes { get; set; }
}

public class ManualAttendanceSaveDto
{
    public int SessionId { get; set; }
    public List<AttendanceMarkItemDto> Items { get; set; } = new();
}

public record QrCheckInOutcomeDto(
    string Status,
    string? StudentName,
    AttendanceStatus? ExistingStatus,
    DateTime? TimestampUtc,
    string Message);

public record AttendanceHistoryRowDto(
    int AttendanceId,
    int SessionId,
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    DateTime SessionStartAtUtc,
    AttendanceStatus Status,
    DateTime? CheckedInAtUtc,
    string? Notes);

public record StudentAttendanceRateDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    int TotalSessions,
    int PresentCount,
    int LateCount,
    int AbsentCount,
    int ExcusedCount,
    decimal AttendanceRatePercent);

public record AbsenceReportRowDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string GroupName,
    int AbsentCount,
    int ConsecutiveAbsences,
    int TotalRecordedSessions,
    decimal AttendanceRatePercent,
    DateTime? LastAbsentAtUtc,
    string? ParentPhone);

public record LectureListItemDto(
    int Id,
    int GroupId,
    string GroupName,
    string CourseName,
    string Title,
    bool HasFile,
    bool HasVideoUrl,
    DateTime CreatedAt);

public class LectureDetailDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? FilePath { get; set; }
    public string? VideoUrl { get; set; }
    public string? TextContent { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}

public class LectureFormDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? FilePath { get; set; }
    public string? VideoUrl { get; set; }
    public string? TextContent { get; set; }
    public bool RemoveExistingFile { get; set; }
}

public record StoredFileDownloadDto(
    string RelativePath,
    string DownloadFileName);

public record AssignmentListItemDto(
    int Id,
    int GroupId,
    string GroupName,
    string CourseName,
    string Title,
    DateTime DueDateUtc,
    decimal MaxScore,
    bool AllowResubmission,
    int SubmissionCount,
    int GradedCount,
    SubmissionStatus? MySubmissionStatus,
    bool? MyIsLate,
    decimal? MyScore,
    int? MySubmissionId);

public class AssignmentSubmissionDto
{
    public int Id { get; set; }
    public int AssignmentId { get; set; }
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string? TextAnswer { get; set; }
    public string? FilePath { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public bool IsLate { get; set; }
    public SubmissionStatus Status { get; set; }
    public decimal? Score { get; set; }
    public decimal MaxScore { get; set; }
    public string? Feedback { get; set; }
    public DateTime? GradedAtUtc { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}

public class AssignmentDetailDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueDateUtc { get; set; }
    public decimal MaxScore { get; set; }
    public bool AllowResubmission { get; set; }
    public DateTime CreatedAt { get; set; }
    public AssignmentSubmissionDto? MySubmission { get; set; }
    public IReadOnlyList<AssignmentSubmissionDto> Submissions { get; set; } = Array.Empty<AssignmentSubmissionDto>();
}

public class AssignmentFormDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueDateCairo { get; set; }
    public decimal MaxScore { get; set; } = 100m;
    public bool AllowResubmission { get; set; }
}

public class AssignmentSubmitDto
{
    public int AssignmentId { get; set; }
    public string? TextAnswer { get; set; }
    public string? FilePath { get; set; }
}

public class AssignmentGradeDto
{
    public int SubmissionId { get; set; }
    public decimal Score { get; set; }
    public string? Feedback { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}
