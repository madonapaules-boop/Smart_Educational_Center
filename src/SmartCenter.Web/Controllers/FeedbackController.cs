using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Student Feedback Survey controller (FR40).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class FeedbackController : Controller
{
    private readonly IFeedbackService _service;
    private readonly IGroupService _groupService;

    public FeedbackController(IFeedbackService service, IGroupService groupService)
    {
        _service = service;
        _groupService = groupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? groupId = null,
        int page = 1,
        int pageSize = PagedResult<StudentFeedbackListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _service.GetPagedAsync(groupId, page, pageSize, ct);
        return View(new FeedbackIndexViewModel { Results = results, GroupId = groupId });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var groups = await _groupService.GetActiveGroupOptionsAsync(ct);
        return View(new FeedbackCreateViewModel { GroupOptions = groups });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FeedbackCreateViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _service.SubmitAsync(new StudentFeedbackCreateDto
        {
            GroupId = model.GroupId,
            Rating = model.Rating,
            Comment = model.Comment
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to submit feedback.");
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "شكراً لك! تم إرسال تقييمك بنجاح.";
        return RedirectToAction(nameof(Index));
    }
}
