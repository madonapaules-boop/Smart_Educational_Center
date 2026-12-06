using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Announcements controller for all roles (Index) and Admin/Teacher (Create).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class AnnouncementsController : Controller
{
    private readonly IAnnouncementService _service;
    private readonly IGroupService _groupService;

    public AnnouncementsController(IAnnouncementService service, IGroupService groupService)
    {
        _service = service;
        _groupService = groupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<AnnouncementListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _service.GetPagedAsync(search, page, pageSize, ct);
        return View(new AnnouncementsIndexViewModel { Results = results, Search = search });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var groups = await _groupService.GetActiveGroupOptionsAsync(ct);
        return View(new AnnouncementCreateViewModel
        {
            Audience = User.IsInRole(RoleNames.Admin) ? AnnouncementAudience.Center : AnnouncementAudience.Group,
            GroupOptions = groups
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AnnouncementCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _service.CreateAndBroadcastAsync(new AnnouncementCreateDto
        {
            Title = model.Title,
            Body = model.Body,
            Audience = model.Audience,
            GroupId = model.GroupId,
            RoleName = model.RoleName,
            SendEmail = model.SendEmail
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to publish announcement.");
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم نشر الإعلان وإرسال التنبيهات بنجاح.";
        return RedirectToAction(nameof(Index));
    }
}
