using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

// ═══════════ Students ═══════════

public class StudentsIndexViewModel
{
    public PagedResult<StudentListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public string? GradeLevel { get; set; }
    public bool IncludeDeleted { get; set; }
}

public class StudentCreateViewModel
{
    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? GradeLevel { get; set; }

    [StringLength(50)]
    public string? StudentCode { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public IFormFile? PhotoFile { get; set; }
}

public class StudentEditViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(50)]
    public string? GradeLevel { get; set; }

    [StringLength(50)]
    public string? StudentCode { get; set; }

    public string? ExistingPhotoPath { get; set; }
    public IFormFile? PhotoFile { get; set; }
}

public class StudentImportViewModel
{
    [Required]
    public IFormFile? ExcelFile { get; set; }

    public StudentImportResultDto? Result { get; set; }
}

// ═══════════ Parents ═══════════

public class ParentsIndexViewModel
{
    public PagedResult<ParentListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
}

public class ParentCreateViewModel
{
    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Address { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

public class ParentEditViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(250)]
    public string? Address { get; set; }
}

public class ParentDetailsViewModel
{
    public ParentDetailDto Parent { get; set; } = new();
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();

    [Required]
    public int StudentId { get; set; }

    [Required]
    [StringLength(50)]
    public string Relationship { get; set; } = "Guardian";
}

// ═══════════ Teachers & Assistants ═══════════

public class TeachersIndexViewModel
{
    public PagedResult<TeacherListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
}

public class TeacherCreateViewModel
{
    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(150)]
    public string? Specialization { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

public class TeacherEditViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(150)]
    public string? Specialization { get; set; }

    public bool IsActive { get; set; } = true;
}

public class AssistantsIndexViewModel
{
    public PagedResult<AssistantListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
}

public class AssistantCreateViewModel
{
    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 6)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public bool CanTakeAttendance { get; set; } = true;
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; } = true;
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

public class AssistantEditViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
    public bool CanTakeAttendance { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; }
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

// ═══════════ Terms, Courses, Rooms ═══════════

public class AcademicTermsIndexViewModel
{
    public PagedResult<AcademicTermDto> Results { get; set; } = new();
    public string? Search { get; set; }
}

public class AcademicTermFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(30)]
    public string AcademicYear { get; set; } = string.Empty;

    [Required]
    [DataType(DataType.Date)]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [Required]
    [DataType(DataType.Date)]
    public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(3);

    public bool IsCurrent { get; set; }
}

public class CoursesIndexViewModel
{
    public PagedResult<CourseDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public string? GradeLevel { get; set; }
}

public class CourseFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [StringLength(40)]
    public string? Code { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(50)]
    public string? GradeLevel { get; set; }
}

public class RoomsIndexViewModel
{
    public PagedResult<RoomDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
}

public class RoomFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, 1000)]
    public int Capacity { get; set; } = 25;

    public bool IsActive { get; set; } = true;
}

// ═══════════ Groups, Schedules, Enrollments ═══════════

public class GroupsIndexViewModel
{
    public PagedResult<GroupListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? CourseId { get; set; }
    public int? TeacherId { get; set; }
    public bool? IsActive { get; set; }
    public IReadOnlyList<LookupOptionDto> CourseOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class GroupFormViewModel
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public int CourseId { get; set; }

    [Required]
    public int TeacherId { get; set; }

    [Range(1, 1000)]
    public int Capacity { get; set; } = 25;

    [StringLength(50)]
    public string? Level { get; set; }

    public bool IsActive { get; set; } = true;

    public IReadOnlyList<LookupOptionDto> CourseOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class GroupDetailsViewModel
{
    public GroupDetailDto Group { get; set; } = new();
    public bool CanManage { get; set; }

    public IReadOnlyList<LookupOptionDto> RoomOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TermOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TransferGroupOptions { get; set; } = Array.Empty<LookupOptionDto>();

    // Add schedule slot inputs
    public int ScheduleRoomId { get; set; }
    public int ScheduleTermId { get; set; }
    public DayOfWeek ScheduleDayOfWeek { get; set; } = DayOfWeek.Saturday;
    public TimeSpan ScheduleStartTime { get; set; } = new(16, 0, 0);
    public TimeSpan ScheduleEndTime { get; set; } = new(18, 0, 0);

    // Enroll student input
    public int EnrollStudentId { get; set; }
}

// ═══════════ Sessions & Weekly Calendar ═══════════

public class SessionsIndexViewModel
{
    public PagedResult<SessionListItemDto> Results { get; set; } = new();
    public int? GroupId { get; set; }
    public SessionStatus? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public bool CanManage { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class SessionRescheduleViewModel
{
    public int SessionId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int RoomId { get; set; }

    [Required]
    [DataType(DataType.Date)]
    public DateTime CairoDate { get; set; } = DateTime.Today;

    [Required]
    public TimeSpan StartTime { get; set; }

    [Required]
    public TimeSpan EndTime { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public IReadOnlyList<LookupOptionDto> RoomOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class SessionMakeupViewModel
{
    [Required]
    public int GroupId { get; set; }

    [Required]
    public int RoomId { get; set; }

    public int? OriginalSessionId { get; set; }
    public bool CancelOriginalSession { get; set; } = true;

    [Required]
    [DataType(DataType.Date)]
    public DateTime CairoDate { get; set; } = DateTime.Today;

    [Required]
    public TimeSpan StartTime { get; set; } = new(16, 0, 0);

    [Required]
    public TimeSpan EndTime { get; set; } = new(18, 0, 0);

    [StringLength(500)]
    public string? Notes { get; set; }

    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> RoomOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class WeeklyCalendarViewModel
{
    public WeeklyCalendarDto Calendar { get; set; } = new();
    public DateTime WeekDate { get; set; }
    public int? GroupId { get; set; }
    public int? TeacherId { get; set; }
    public int? RoomId { get; set; }
    public int? StudentId { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TeacherOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> RoomOptions { get; set; } = Array.Empty<LookupOptionDto>();
}
