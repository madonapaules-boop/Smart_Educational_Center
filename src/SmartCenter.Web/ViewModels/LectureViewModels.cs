using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;

namespace SmartCenter.Web.ViewModels;

public class LecturesIndexViewModel
{
    public PagedResult<LectureListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? GroupId { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public bool CanManage { get; set; }
}

public class LectureFormViewModel
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "Group")]
    public int GroupId { get; set; }

    [Required]
    [MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(1000)]
    [Url]
    public string? VideoUrl { get; set; }

    public string? TextContent { get; set; }

    public IFormFile? File { get; set; }
    public string? ExistingFilePath { get; set; }
    public bool RemoveExistingFile { get; set; }

    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}
