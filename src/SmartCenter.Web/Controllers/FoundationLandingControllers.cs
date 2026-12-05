using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AuditLogsController : Controller
{
    private readonly IAuditLogQueryService _auditQuery;

    public AuditLogsController(IAuditLogQueryService auditQuery)
    {
        _auditQuery = auditQuery;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? entityName = null,
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<AuditLogDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _auditQuery.GetLogsAsync(entityName, search, page, pageSize, ct);
        return View(new AuditLogsIndexViewModel
        {
            Results = results,
            EntityName = entityName,
            Search = search
        });
    }
}

[AllowAnonymous]
public class HomeController : Controller
{
    private readonly IRegistrationRequestService _registrationService;

    public HomeController(IRegistrationRequestService registrationService)
    {
        _registrationService = registrationService;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpGet]
    public IActionResult Register() => View(new PublicRegisterRequestViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(PublicRegisterRequestViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _registrationService.SubmitPublicRequestAsync(
            model.FullName, model.Email, model.Phone, model.RequestedRole, model.Notes, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to submit request.");
            return View(model);
        }

        TempData["Success"] = "تم استلام طلب التسجيل بنجاح وسيتم مراجعته من الإدارة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Error() => View("~/Views/Shared/Error500.cshtml");

    [HttpGet]
    public new IActionResult StatusCode(int code) => code switch
    {
        403 => View("~/Views/Shared/Error403.cshtml"),
        404 => View("~/Views/Shared/Error404.cshtml"),
        _ => View("~/Views/Shared/Error500.cshtml")
    };
}

[Authorize]
public class DashboardController : Controller
{
    // TODO(T3.2): replace stub landing with full role-specific dashboards.
    [HttpGet]
    public IActionResult Index() => View();
}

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
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var items = string.IsNullOrEmpty(_currentUser.UserId)
            ? Array.Empty<NotificationDto>()
            : await _notifications.GetRecentForUserAsync(_currentUser.UserId, 30, ct);
        return View(items);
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
        {
            await _notifications.MarkAsReadAsync(id, _currentUser.UserId, ct);
        }
        return RedirectToAction(nameof(Index));
    }
}
