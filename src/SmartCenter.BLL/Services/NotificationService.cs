using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Full INotificationService with in-app notifications, MailKit
//              email dispatch, paginated inbox, mark-all-read, and wa.me links.
// Notes:       StageInApp never calls SaveChangesAsync() (Part 13.2).
// ═══════════════════════════════════════════════════════════════════════════
public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        ApplicationDbContext db,
        IEmailSender? emailSender = null,
        ILogger<NotificationService>? logger = null)
    {
        _db = db;
        _emailSender = emailSender ?? new DevEmailSender(Microsoft.Extensions.Logging.Abstractions.NullLogger<DevEmailSender>.Instance);
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<NotificationService>.Instance;
    }

    public void StageInApp(
        string userId,
        string title,
        string message,
        NotificationType type = NotificationType.System,
        string? linkUrl = null)
    {
        _db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            LinkUrl = linkUrl,
            IsRead = false,
            EmailSent = false
        });
    }

    public async Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default)
    {
        return await _db.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead, ct);
    }

    public async Task<IReadOnlyList<NotificationDto>> GetRecentForUserAsync(string userId, int take = 20, CancellationToken ct = default)
    {
        var capped = Math.Clamp(take, 1, 50);
        return await _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(capped)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.LinkUrl, n.Type, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<PagedResult<NotificationDto>> GetPagedForUserAsync(
        string userId,
        bool unreadOnly,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<NotificationDto>.Normalize(pageNumber, pageSize);

        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.LinkUrl, n.Type, n.IsRead, n.CreatedAt))
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, ct);

        if (notification != null && !notification.IsRead)
        {
            notification.IsRead = true;
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task MarkAllAsReadAsync(string userId, CancellationToken ct = default)
    {
        var unread = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(ct);

        if (unread.Count == 0)
            return;

        foreach (var item in unread)
        {
            item.IsRead = true;
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task SendDirectAsync(
        string userId,
        string title,
        string message,
        NotificationType type,
        string? linkUrl = null,
        bool sendEmail = false,
        CancellationToken ct = default)
    {
        var row = new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            LinkUrl = linkUrl,
            IsRead = false,
            EmailSent = false
        };
        _db.Notifications.Add(row);
        await _db.SaveChangesAsync(ct);

        if (!sendEmail)
            return;

        var email = await _db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive && !u.IsDeleted)
            .Select(u => u.Email)
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(email))
            return;

        try
        {
            await _emailSender.SendAsync(email, title, $"<p>{System.Net.WebUtility.HtmlEncode(message)}</p>", ct);
            row.EmailSent = true;
            await _db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            // Non-critical external SMTP failure must never fail domain workflows (T1.4 UC-05 A2)
            _logger.LogWarning(ex, "Failed sending notification email to user {UserId}", userId);
        }
    }

    public string BuildWhatsAppLink(string? phone, string prefilledText)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return string.Empty;

        var digits = Regex.Replace(phone, @"[^\d]", "");
        if (string.IsNullOrEmpty(digits))
            return string.Empty;

        // Normalize Egyptian mobile numbers (e.g. 010xxxxxxxx -> 2010xxxxxxxx)
        if (digits.StartsWith("00"))
        {
            digits = digits[2..];
        }
        else if (digits.StartsWith("0") && digits.Length == 11)
        {
            digits = "2" + digits;
        }

        var encoded = Uri.EscapeDataString(prefilledText ?? string.Empty);
        return $"https://wa.me/{digits}?text={encoded}";
    }
}
