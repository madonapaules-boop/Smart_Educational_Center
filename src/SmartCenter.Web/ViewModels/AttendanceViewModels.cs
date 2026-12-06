using System.ComponentModel.DataAnnotations;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

public class AttendanceIndexViewModel
{
    public PagedResult<AttendanceSessionSummaryDto> Sessions { get; set; } = new();
    public int? GroupId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public bool CanTakeAttendance { get; set; }
}

public class AttendanceTakeViewModel
{
    public int SessionId { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public SessionStatus SessionStatus { get; set; }
    public List<AttendanceTakeRowViewModel> Rows { get; set; } = new();
}

public class AttendanceTakeRowViewModel
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public DateTime? CheckedInAtUtc { get; set; }
    [MaxLength(500)]
    public string? Notes { get; set; }
}

public class QrScannerViewModel
{
    public int? SelectedSessionId { get; set; }
    public IReadOnlyList<LookupOptionDto> SessionOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class QrCheckInRequestViewModel
{
    [Required]
    public int SessionId { get; set; }

    [Required]
    [MaxLength(128)]
    public string QrToken { get; set; } = string.Empty;
}

public class AttendanceHistoryViewModel
{
    public PagedResult<AttendanceHistoryRowDto> History { get; set; } = new();
    public IReadOnlyList<StudentAttendanceRateDto> Rates { get; set; } = Array.Empty<StudentAttendanceRateDto>();
    public int? GroupId { get; set; }
    public int? StudentId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public bool IsStudentOrParentView { get; set; }
}

public class AbsenceReportViewModel
{
    public PagedResult<AbsenceReportRowDto> Results { get; set; } = new();
    public int? GroupId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}
