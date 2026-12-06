using System.ComponentModel.DataAnnotations;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

public class NotificationsIndexViewModel
{
    public PagedResult<NotificationDto> Results { get; set; } = new();
    public bool UnreadOnly { get; set; }
}

public class AnnouncementsIndexViewModel
{
    public PagedResult<AnnouncementListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
}

public class AnnouncementCreateViewModel
{
    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Body { get; set; } = string.Empty;

    public AnnouncementAudience Audience { get; set; } = AnnouncementAudience.Center;
    public int? GroupId { get; set; }
    public RoleName? RoleName { get; set; }
    public bool SendEmail { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class FeedbackIndexViewModel
{
    public PagedResult<StudentFeedbackListItemDto> Results { get; set; } = new();
    public int? GroupId { get; set; }
}

public class FeedbackCreateViewModel
{
    [Required]
    public int GroupId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; } = 5;

    [StringLength(1000)]
    public string? Comment { get; set; }

    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class MockCheckoutViewModel
{
    public string ProviderTransactionId { get; set; } = string.Empty;
    public int SubscriptionId { get; set; }
    public decimal Amount { get; set; }
    public string ReturnUrl { get; set; } = "/Parent/Dues";
}

public class PaymentReturnViewModel
{
    public bool Succeeded { get; set; }
    public int? PaymentId { get; set; }
    public string? TransactionId { get; set; }
    public string? Message { get; set; }
}
