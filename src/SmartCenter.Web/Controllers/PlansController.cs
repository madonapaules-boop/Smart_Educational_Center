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
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: PlansController (Admin CRUD & active toggle for Monthly,
//              PerTerm, and PerSession subscription plans, FR29).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class PlansController : Controller
{
    private readonly ISubscriptionPlanService _planService;

    public PlansController(ISubscriptionPlanService planService)
    {
        _planService = planService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        PlanBillingMode? billingMode = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = PagedResult<SubscriptionPlanListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _planService.GetPagedAsync(search, billingMode, isActive, page, pageSize, ct);
        return View(new PlansIndexViewModel
        {
            Results = results,
            Search = search,
            BillingMode = billingMode,
            IsActive = isActive
        });
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new PlanFormViewModel { IsActive = true, BillingMode = PlanBillingMode.Monthly });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(PlanFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _planService.CreateAsync(new SubscriptionPlanFormDto
        {
            Name = model.Name,
            BillingMode = model.BillingMode,
            Amount = model.Amount,
            IsActive = model.IsActive
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create plan.");
            return View(model);
        }

        TempData["Success"] = "تم إنشاء خطة الاشتراك بنجاح. / Subscription plan created successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _planService.GetForEditAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        return View(new PlanFormViewModel
        {
            Id = d.Id,
            Name = d.Name,
            BillingMode = d.BillingMode,
            Amount = d.Amount,
            IsActive = d.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(PlanFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _planService.UpdateAsync(new SubscriptionPlanFormDto
        {
            Id = model.Id,
            Name = model.Name,
            BillingMode = model.BillingMode,
            Amount = model.Amount,
            IsActive = model.IsActive
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update plan.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث خطة الاشتراك بنجاح. / Subscription plan updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct = default)
    {
        var result = await _planService.ToggleActiveAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تحديث حالة الخطة بنجاح. / Plan status updated."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }
}
