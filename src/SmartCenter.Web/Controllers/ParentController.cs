using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: Parent Portal controller matching _SidebarNav routes:
//              /Parent/Children, /Parent/Progress, /Parent/Dues, /Parent/Receipts,
//              plus online payment initiation (/Parent/PayDue).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Parent)]
public class ParentController : Controller
{
    private readonly IParentPortalService _portal;
    private readonly IOnlinePaymentService _onlinePayment;
    private readonly IPdfService _pdfService;

    public ParentController(
        IParentPortalService portal,
        IOnlinePaymentService onlinePayment,
        IPdfService pdfService)
    {
        _portal = portal;
        _onlinePayment = onlinePayment;
        _pdfService = pdfService;
    }

    [HttpGet]
    public async Task<IActionResult> Children(CancellationToken ct)
    {
        var children = await _portal.GetMyChildrenAsync(ct);
        return View(children);
    }

    [HttpGet]
    public async Task<IActionResult> Progress(int? studentId, CancellationToken ct)
    {
        var children = await _portal.GetMyChildrenAsync(ct);
        if (!children.Any())
            return View(null);

        var targetId = studentId ?? children[0].StudentId;
        ViewData["Children"] = children;

        var result = await _portal.GetChildProgressAsync(targetId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> Dues(CancellationToken ct)
    {
        var dues = await _portal.GetMyDuesAsync(ct);
        return View(dues);
    }

    [HttpGet]
    public async Task<IActionResult> Receipts(CancellationToken ct)
    {
        var receipts = await _portal.GetMyReceiptsAsync(ct);
        return View(receipts);
    }

    [HttpGet]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct)
    {
        try
        {
            var pdfBytes = await _pdfService.GeneratePaymentReceiptAsync(id, ct);
            return File(pdfBytes, "application/pdf", $"Receipt-{id}.pdf");
        }
        catch (UnauthorizedAccessException)
        {
            return View("~/Views/Shared/Error403.cshtml");
        }
        catch (KeyNotFoundException)
        {
            return View("~/Views/Shared/Error404.cshtml");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PayDue(int subscriptionId, int? installmentId, decimal amount, CancellationToken ct)
    {
        var baseUrl = $"{Request.Scheme}://{Request.Host}";
        var result = await _onlinePayment.InitiateOnlinePaymentAsync(subscriptionId, installmentId, amount, baseUrl, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded || result.Data == null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to initiate online payment.";
            return RedirectToAction(nameof(Dues));
        }

        return Redirect(result.Data.RedirectUrl);
    }
}
