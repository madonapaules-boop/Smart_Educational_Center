using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Base in-app INotificationService. StageInApp adds rows to DbContext
//              without SaveChanges (Part 13.2).
// What is left:// TODO(T3.1): extend with SMTP email dispatch and WhatsApp links.
// ═══════════════════════════════════════════════════════════════════════════
public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db)
    {
        _db = db;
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
}
