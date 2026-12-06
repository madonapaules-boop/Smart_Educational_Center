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
// What exists: PaymentsController for payment history, cash/transfer/wallet
//              recording (BR-08, BR-10, BR-14), Admin refunds (D-16, BR-16),
//              and PDF Receipt download via IPdfService (FR31, BR-07).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class PaymentsController : Controller
{
    private readonly IPaymentService _paymentService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IPdfService _pdfService;
    private readonly IOwnershipService _ownership;

    public PaymentsController(
        IPaymentService paymentService,
        ISubscriptionService subscriptionService,
        IPdfService pdfService,
        IOwnershipService ownership)
    {
        _paymentService = paymentService;
        _subscriptionService = subscriptionService;
        _pdfService = pdfService;
        _ownership = ownership;
    }

    private async Task<bool> CanRecordAsync(CancellationToken ct)
    {
        if (User.IsInRole(RoleNames.Admin)) return true;
        if (User.IsInRole(RoleNames.Assistant))
            return await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanRecordPayments, ct);
        return false;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? subscriptionId = null,
        PaymentMethod? method = null,
        PaymentStatus? status = null,
        int page = 1,
        int pageSize = PagedResult<PaymentListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Teacher))
            return StatusCode(403);

        if (User.IsInRole(RoleNames.Assistant) && !await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanRecordPayments, ct))
            return StatusCode(403);

        var results = await _paymentService.GetPagedAsync(search, subscriptionId, method, status, page, pageSize, ct);
        return View(new PaymentsIndexViewModel
        {
            Results = results,
            Search = search,
            SubscriptionId = subscriptionId,
            Method = method,
            Status = status,
            CanRecordPayments = await CanRecordAsync(ct),
            CanRefund = User.IsInRole(RoleNames.Admin)
        });
    }

    [Authorize(Policy = PolicyNames.CanRecordPayments)]
    [HttpGet]
    public async Task<IActionResult> Record(int? subscriptionId = null, int? installmentId = null, CancellationToken ct = default)
    {
        var model = new PaymentRecordViewModel
        {
            SubscriptionId = subscriptionId ?? 0,
            InstallmentId = installmentId,
            PayableSubscriptions = await _paymentService.GetPayableSubscriptionOptionsAsync(ct)
        };

        if (subscriptionId.HasValue && subscriptionId.Value > 0)
        {
            var prep = await _paymentService.PrepareRecordAsync(subscriptionId.Value, installmentId, ct);
            if (!prep.Succeeded)
            {
                var mapped = ControllerResultHelper.MapFailure(this, prep);
                if (mapped != null) return mapped;
                TempData["Warning"] = prep.ErrorMessage;
                return View(model);
            }

            model.Amount = prep.Data!.Amount;
            model.SubscriptionRowVersionBase64 = prep.Data.SubscriptionRowVersionBase64;
            var detail = await _subscriptionService.GetByIdAsync(subscriptionId.Value, ct);
            if (detail.Succeeded) model.SelectedSubscription = detail.Data;
        }

        return View(model);
    }

    [Authorize(Policy = PolicyNames.CanRecordPayments)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Record(PaymentRecordViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateRecordOptionsAsync(model, ct);
            return View(model);
        }

        var result = await _paymentService.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = model.SubscriptionId,
            InstallmentId = model.InstallmentId,
            Amount = model.Amount,
            Method = model.Method,
            Notes = model.Notes,
            SubscriptionRowVersionBase64 = model.SubscriptionRowVersionBase64
        }, ct);

        if (!result.Succeeded)
        {
            if (result.FailureKind == FailureKind.Conflict)
            {
                TempData["Error"] = result.ErrorMessage;
                return RedirectToAction(nameof(Record), new { subscriptionId = model.SubscriptionId, installmentId = model.InstallmentId });
            }

            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to record payment.");
            await PopulateRecordOptionsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] = "تم تسجيل الدفعة وإصدار الإيصال بنجاح. / Payment recorded and receipt ready.";
        return RedirectToAction(nameof(Index), new { subscriptionId = model.SubscriptionId });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Refund(int id, int? subscriptionId, string? reason, string rowVersionBase64, CancellationToken ct = default)
    {
        var result = await _paymentService.RefundPaymentAsync(new PaymentRefundDto
        {
            PaymentId = id,
            Reason = reason,
            RowVersionBase64 = rowVersionBase64
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم استرداد الدفعة وتحديث الرصيد. / Payment refunded and balance updated."
            : result.ErrorMessage;

        return subscriptionId.HasValue
            ? RedirectToAction(nameof(SubscriptionsController.Details), "Subscriptions", new { id = subscriptionId.Value })
            : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessPaymentAsync(id, ct))
            return StatusCode(403);

        try
        {
            var pdfBytes = await _pdfService.GeneratePaymentReceiptAsync(id, ct);
            return File(pdfBytes, "application/pdf", $"receipt-{id}.pdf");
        }
        catch (UnauthorizedAccessException)
        {
            return StatusCode(403);
        }
        catch (KeyNotFoundException)
        {
            return StatusCode(404);
        }
        catch (InvalidOperationException ex)
        {
            TempData["Warning"] = ex.Message;
            return RedirectToAction(nameof(Index));
        }
    }

    private async Task PopulateRecordOptionsAsync(PaymentRecordViewModel model, CancellationToken ct)
    {
        model.PayableSubscriptions = await _paymentService.GetPayableSubscriptionOptionsAsync(ct);
        if (model.SubscriptionId > 0)
        {
            var detail = await _subscriptionService.GetByIdAsync(model.SubscriptionId, ct);
            if (detail.Succeeded)
            {
                model.SelectedSubscription = detail.Data;
                if (string.IsNullOrWhiteSpace(model.SubscriptionRowVersionBase64))
                    model.SubscriptionRowVersionBase64 = detail.Data!.RowVersionBase64;
            }
        }
    }
}
