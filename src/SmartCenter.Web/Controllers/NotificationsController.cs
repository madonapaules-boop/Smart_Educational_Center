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
        var count = string.IsNullOrEmpty(_currentUser.UserId)
            ? 0
            : await _notifications.GetUnreadCountAsync(_currentUser.UserId, ct);
        return Json(new { count });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_currentUser.UserId))
            await _notifications.MarkAsReadAsync(id, _currentUser.UserId, ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        if (!string.IsNullOrEmpty(_currentUser.UserId))
            await _notifications.MarkAllAsReadAsync(_currentUser.UserId, ct);
        TempData["Success"] = "تم تحديد جميع الإشعارات كمقروءة.";
        return RedirectToAction(nameof(Index));
    }
}
