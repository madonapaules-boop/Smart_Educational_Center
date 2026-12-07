using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;
using SmartCenter.BLL.Services;
using SmartCenter.Web.Constants;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: PaymentWebhookController handling Paymob HMAC-verified webhooks
//              and interactive Mock sandbox checkout for offline demo.
// ═══════════════════════════════════════════════════════════════════════════
public class PaymentWebhookController : Controller
{
    private readonly IOnlinePaymentService _onlinePayment;
    private readonly MockPaymentGateway _mockGateway;
    private readonly IOptions<PaymobOptions> _paymobOptions;

    public PaymentWebhookController(
        IOnlinePaymentService onlinePayment,
        MockPaymentGateway mockGateway,
        IOptions<PaymobOptions> paymobOptions)
    {
        _onlinePayment = onlinePayment;
        _mockGateway = mockGateway;
        _paymobOptions = paymobOptions;
    }

    private bool IsMockEnabled =>
        _paymobOptions.Value.UseMock || string.IsNullOrWhiteSpace(_paymobOptions.Value.ApiKey);

    [AllowAnonymous]
    [HttpPost]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Paymob([FromQuery] string? hmac, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var payload = await reader.ReadToEndAsync(ct);

        var signature = !string.IsNullOrWhiteSpace(hmac)
            ? hmac
            : Request.Headers["X-Paymob-Hmac"].ToString();

        var result = await _onlinePayment.ProcessWebhookAsync(payload, signature, ct);

        if (!result.Succeeded)
        {
            return result.FailureKind switch
            {
                FailureKind.Forbidden => Unauthorized(new { error = result.ErrorMessage }),
                FailureKind.NotFound => NotFound(new { error = result.ErrorMessage }),
                _ => BadRequest(new { error = result.ErrorMessage })
            };
        }

        return Ok(new { paymentId = result.Data, status = "processed" });
    }

    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Parent},{RoleNames.Student}")]
    [HttpGet]
    public IActionResult MockCheckout(string txId, int subscriptionId, decimal amount, string? returnUrl)
    {
        if (!IsMockEnabled) return NotFound();

        return View(new MockCheckoutViewModel
        {
            ProviderTransactionId = txId,
            SubscriptionId = subscriptionId,
            Amount = amount,
            ReturnUrl = string.IsNullOrWhiteSpace(returnUrl) ? "/Parent/Dues" : returnUrl
        });
    }

    [Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Parent},{RoleNames.Student}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MockComplete(string txId, decimal amount, bool succeed, CancellationToken ct)
    {
        if (!IsMockEnabled) return NotFound();

        var payload = JsonSerializer.Serialize(new
        {
            providerTransactionId = txId,
            isPaid = succeed,
            amount
        });
        var hmac = _mockGateway.ComputeSignature(payload);

        var result = await _onlinePayment.ProcessWebhookAsync(payload, hmac, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Webhook processing failed.";
            return RedirectToAction(nameof(Return), new { succeeded = false, txId });
        }

        return RedirectToAction(nameof(Return), new { succeeded = succeed, paymentId = result.Data, txId });
    }

    [Authorize]
    [HttpGet]
    public IActionResult Return(bool succeeded, int? paymentId = null, string? txId = null)
    {
        return View(new PaymentReturnViewModel
        {
            Succeeded = succeeded,
            PaymentId = paymentId,
            TransactionId = txId,
            Message = succeeded
                ? "تمت عملية الدفع بنجاح وتم إصدار الإيصال وإرسال الإشعار."
                : "لم تكتمل عملية الدفع."
        });
    }
}
