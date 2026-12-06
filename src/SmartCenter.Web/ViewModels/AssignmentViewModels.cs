using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;

namespace SmartCenter.Web.ViewModels;

public class AssignmentsIndexViewModel
{
    public PagedResult<AssignmentListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? GroupId { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public bool CanManage { get; set; }
    public bool IsStudent { get; set; }
}

public class AssignmentFormViewModel
{
    public int Id { get; set; }

    [Required]
    public int GroupId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(4000)]
    public string? Description { get; set; }

    [Required]
    public DateTime DueDateCairo { get; set; } = DateTime.UtcNow.AddDays(3);

    [Range(0.01, 10000)]
    public decimal MaxScore { get; set; } = 100m;

    public bool AllowResubmission { get; set; }

    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class AssignmentDetailsViewModel
{
    public AssignmentDetailDto Assignment { get; set; } = new();
    public AssignmentSubmitViewModel SubmitForm { get; set; } = new();
    public bool CanManage { get; set; }
    public bool IsStudent { get; set; }
}

public class AssignmentSubmitViewModel
{
    [Required]
    public int AssignmentId { get; set; }

    [MaxLength(10000)]
    public string? TextAnswer { get; set; }

    public IFormFile? File { get; set; }
}

public class AssignmentGradeViewModel
{
    public int SubmissionId { get; set; }
    public int AssignmentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public string? TextAnswer { get; set; }
    public bool HasFile { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public bool IsLate { get; set; }
    public decimal MaxScore { get; set; }

    [Required]
    public decimal Score { get; set; }

    [MaxLength(1000)]
    public string? Feedback { get; set; }

    [Required]
    public string RowVersionBase64 { get; set; } = string.Empty;
}
