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
// What exists: SubscriptionsController managing subscriptions, discounts &
//              scholarships (BR-09), installment schedules (FR30), RowVersion
//              concurrency (BR-10), overdue views (BR-12), and reminder triggers.
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class SubscriptionsController : Controller
{
    private readonly ISubscriptionService _subscriptionService;
    private readonly ISubscriptionPlanService _planService;
    private readonly IOwnershipService _ownership;

    public SubscriptionsController(
        ISubscriptionService subscriptionService,
        ISubscriptionPlanService planService,
        IOwnershipService ownership)
    {
        _subscriptionService = subscriptionService;
        _planService = planService;
        _ownership = ownership;
    }

    private async Task<bool> CanAccessFinanceDeskAsync(CancellationToken ct)
    {
        if (User.IsInRole(RoleNames.Admin)) return true;
        if (User.IsInRole(RoleNames.Assistant))
            return await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanRecordPayments, ct);
        return false;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? studentId = null,
        int? groupId = null,
        SubscriptionStatus? status = null,
        int page = 1,
        int pageSize = PagedResult<SubscriptionListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Teacher))
            return StatusCode(403);

        if (User.IsInRole(RoleNames.Assistant) && !await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanRecordPayments, ct))
            return StatusCode(403);

        await _subscriptionService.EvaluateOverdueAsync(ct);
        var results = await _subscriptionService.GetPagedAsync(search, studentId, groupId, status, page, pageSize, ct);
        var canDesk = await CanAccessFinanceDeskAsync(ct);

        return View(new SubscriptionsIndexViewModel
        {
            Results = results,
            Search = search,
            StudentId = studentId,
            GroupId = groupId,
            Status = status,
            CanCreateOrEdit = User.IsInRole(RoleNames.Admin),
            CanRecordPayments = canDesk,
            GroupOptions = await _subscriptionService.GetGroupOptionsAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        await _subscriptionService.EvaluateOverdueAsync(ct);

        var result = await _subscriptionService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var detail = result.Data!;
        var todayCairo = CairoTimeHelper.ToCairo(DateTime.UtcNow).Date;

        return View(new SubscriptionDetailsViewModel
        {
            Subscription = detail,
            IsAdmin = User.IsInRole(RoleNames.Admin),
            CanRecordPayments = await CanAccessFinanceDeskAsync(ct),
            GenerateInstallments = new InstallmentGenerateViewModel
            {
                SubscriptionId = detail.Id,
                Count = 3,
                FirstDueDateCairo = todayCairo,
                IntervalDays = 30,
                RowVersionBase64 = detail.RowVersionBase64
            }
        });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Create(int? studentId = null, int? groupId = null, CancellationToken ct = default)
    {
        var model = new SubscriptionFormViewModel
        {
            StudentId = studentId ?? 0,
            GroupId = groupId ?? 0
        };
        await PopulateOptionsAsync(model, ct);
        return View(model);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SubscriptionFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        var result = await _subscriptionService.CreateAsync(new SubscriptionFormDto
        {
            StudentId = model.StudentId,
            GroupId = model.GroupId,
            PlanId = model.PlanId,
            DiscountType = model.DiscountType,
            DiscountValue = model.DiscountValue,
            ScholarshipType = model.ScholarshipType,
            ScholarshipValue = model.ScholarshipValue
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create subscription.");
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] = "تم إنشاء الاشتراك بنجاح. / Subscription created successfully.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _subscriptionService.GetForEditAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        var model = new SubscriptionFormViewModel
        {
            Id = d.Id,
            StudentId = d.StudentId,
            GroupId = d.GroupId,
            PlanId = d.PlanId,
            DiscountType = d.DiscountType,
            DiscountValue = d.DiscountValue,
            ScholarshipType = d.ScholarshipType,
            ScholarshipValue = d.ScholarshipValue,
            RowVersionBase64 = d.RowVersionBase64
        };
        await PopulateOptionsAsync(model, ct);
        return View(model);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(SubscriptionFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        var result = await _subscriptionService.UpdateAsync(new SubscriptionFormDto
        {
            Id = model.Id,
            StudentId = model.StudentId,
            GroupId = model.GroupId,
            PlanId = model.PlanId,
            DiscountType = model.DiscountType,
            DiscountValue = model.DiscountValue,
            ScholarshipType = model.ScholarshipType,
            ScholarshipValue = model.ScholarshipValue,
            RowVersionBase64 = model.RowVersionBase64
        }, ct);

        if (!result.Succeeded)
        {
            if (result.FailureKind == FailureKind.Conflict)
            {
                TempData["Error"] = result.ErrorMessage;
                return RedirectToAction(nameof(Edit), new { id = model.Id });
            }

            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update subscription.");
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث الاشتراك بنجاح. / Subscription updated.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string rowVersionBase64, CancellationToken ct = default)
    {
        var result = await _subscriptionService.CancelAsync(id, rowVersionBase64, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إلغاء الاشتراك. / Subscription cancelled."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateInstallments(InstallmentGenerateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "يرجى مراجعة بيانات جدول الأقساط. / Please review installment schedule fields.";
            return RedirectToAction(nameof(Details), new { id = model.SubscriptionId });
        }

        var result = await _subscriptionService.GenerateInstallmentsAsync(new InstallmentPlanGenerateDto
        {
            SubscriptionId = model.SubscriptionId,
            Count = model.Count,
            FirstDueDateCairo = model.FirstDueDateCairo,
            IntervalDays = model.IntervalDays,
            RowVersionBase64 = model.RowVersionBase64
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إنشاء جدول الأقساط بنجاح. / Installment schedule generated."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id = model.SubscriptionId });
    }

    [Authorize(Policy = PolicyNames.CanRecordPayments)]
    [HttpGet]
    public async Task<IActionResult> Overdue(
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<OverdueSubscriptionDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _subscriptionService.GetOverduePagedAsync(search, page, pageSize, ct);
        return View(new OverdueIndexViewModel
        {
            Results = results,
            Search = search
        });
    }

    [Authorize(Policy = PolicyNames.CanRecordPayments)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SendOverdueReminders(int? subscriptionId = null, string? returnTo = null, CancellationToken ct = default)
    {
        var result = await _subscriptionService.SendOverdueRemindersAsync(subscriptionId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (result.Succeeded)
        {
            var r = result.Data!;
            TempData["Success"] = $"تم إرسال التذكيرات لـ {r.OverdueSubscriptionsEvaluated} اشتراك متأخر ({r.NotificationsStaged} إشعار داخلي). / Sent reminders for {r.OverdueSubscriptionsEvaluated} overdue subscription(s).";
        }
        else
        {
            TempData["Error"] = result.ErrorMessage;
        }

        if (string.Equals(returnTo, "Details", StringComparison.OrdinalIgnoreCase) && subscriptionId.HasValue)
            return RedirectToAction(nameof(Details), new { id = subscriptionId.Value });

        return RedirectToAction(nameof(Overdue));
    }

    private async Task PopulateOptionsAsync(SubscriptionFormViewModel model, CancellationToken ct)
    {
        model.StudentOptions = await _subscriptionService.GetStudentOptionsAsync(ct);
        model.GroupOptions = await _subscriptionService.GetGroupOptionsAsync(ct);
        model.PlanOptions = await _planService.GetActivePlanOptionsAsync(ct);
    }
}
