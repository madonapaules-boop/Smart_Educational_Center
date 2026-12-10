using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Paginated Notifications inbox, UnreadCount JSON, MarkRead, MarkAllRead.
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notifications;
    private readonly ICurrentUserService _currentUser;

    public NotificationsController(INotificationService notifications, ICurrentUserService currentUser)
    {
        _notifications = notifications;
        _currentUser = currentUser;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        bool unreadOnly = false,
        int page = 1,
        int pageSize = PagedResult<NotificationDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? string.Empty;
        var results = string.IsNullOrEmpty(userId)
            ? new PagedResult<NotificationDto>()
            : await _notifications.GetPagedForUserAsync(userId, unreadOnly, page, pageSize, ct);

        return View(new NotificationsIndexViewModel { Results = results, UnreadOnly = unreadOnly });
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        if (string.IsNullOrEmpty(userId))
            return Json(new { count = 0, items = Array.Empty<object>() });

        var unreadPage = await _notifications.GetPagedForUserAsync(userId, unreadOnly: true, 1, 5, ct);
        var items = unreadPage.Items.Select(n => new
        {
            id = n.Id,
            title = n.Title,
            message = n.Message,
            linkUrl = string.IsNullOrWhiteSpace(n.LinkUrl) ? "/Notifications" : n.LinkUrl,
            createdAt = Helpers.CairoTimeHelper.Format(n.CreatedAt)
        });

        return Json(new { count = unreadPage.TotalCount, items });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        if (!string.IsNullOrEmpty(userId))
            await _notifications.MarkAsReadAsync(id, userId, ct);

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            var count = string.IsNullOrEmpty(userId) ? 0 : await _notifications.GetUnreadCountAsync(userId, ct);
            return Json(new { count });
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var userId = _currentUser.UserId;
        if (!string.IsNullOrEmpty(userId))
            await _notifications.MarkAllAsReadAsync(userId, ct);

        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        {
            return Json(new { count = 0 });
        }

        TempData["Success"] = "تم تحديد جميع الإشعارات كمقروءة.";
        return RedirectToAction(nameof(Index));
    }
}
