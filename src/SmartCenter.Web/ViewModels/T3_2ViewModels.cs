using SmartCenter.BLL.Dtos;

namespace SmartCenter.Web.ViewModels;

public class FinancialReportViewModel
{
    public FinancialReportDto Report { get; set; } = new();
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class AttendanceReportFilterViewModel
{
    public AttendanceReportDto Report { get; set; } = new();
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class PerformanceReportViewModel
{
    public PerformanceReportDto Report { get; set; } = new();
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class BackupIndexViewModel
{
    public IReadOnlyList<AuditLogDto> RecentExports { get; set; } = Array.Empty<AuditLogDto>();
}
