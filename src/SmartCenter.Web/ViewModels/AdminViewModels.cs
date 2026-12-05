using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

public class CenterSettingsViewModel
{
    [Required]
    [StringLength(200)]
    public string Name { get; set; } = string.Empty;

    public string? LogoPath { get; set; }
    public IFormFile? LogoFile { get; set; }

    [StringLength(20)]
    public string? PrimaryColor { get; set; }

    [StringLength(20)]
    public string? SecondaryColor { get; set; }

    [StringLength(30)]
    public string? ContactPhone { get; set; }

    [EmailAddress]
    [StringLength(256)]
    public string? ContactEmail { get; set; }

    [StringLength(300)]
    public string? Address { get; set; }

    [Required]
    [StringLength(20)]
    public string CurrencyLabel { get; set; } = "EGP";
}

public class UsersIndexViewModel
{
    public PagedResult<UserListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public string? RoleFilter { get; set; }
    public bool IncludeDeleted { get; set; }
}

public class AssistantPermissionsViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;
    public bool CanTakeAttendance { get; set; }
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; }
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }
}

public class RegistrationRequestsIndexViewModel
{
    public PagedResult<RegistrationRequestListDto> Results { get; set; } = new();
    public RegistrationStatus? StatusFilter { get; set; }
    public string? Search { get; set; }
}

public class AuditLogsIndexViewModel
{
    public PagedResult<AuditLogDto> Results { get; set; } = new();
    public string? EntityName { get; set; }
    public string? Search { get; set; }
}
