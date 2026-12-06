using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: IPaymentGateway adapters:
//              - MockPaymentGateway (100% offline demo with HMAC-SHA256 verification)
//              - PaymobPaymentGateway (Paymob Sandbox REST + HMAC-SHA512 verification)
//              - ConfigurablePaymentGateway (selects Mock vs Paymob via PaymobOptions)
// ═══════════════════════════════════════════════════════════════════════════
public class MockPaymentGateway : IPaymentGateway
{
    private readonly IOptions<PaymobOptions> _options;

    public MockPaymentGateway(IOptions<PaymobOptions> options)
    {
        _options = options;
    }

    private string EffectiveSecret =>
        string.IsNullOrWhiteSpace(_options.Value.HmacSecret)
            ? "mock-sandbox-hmac-secret"
            : _options.Value.HmacSecret;

    public Task<PaymentIntentResult> CreatePaymentIntentAsync(PaymentIntentRequest request, CancellationToken ct = default)
    {
        var txId = $"MOCK-{Guid.NewGuid():N}"[..24];
        var redirectUrl = $"/PaymentWebhook/MockCheckout?txId={Uri.EscapeDataString(txId)}"
                        + $"&subscriptionId={request.SubscriptionId}"
                        + $"&amount={request.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
                        + $"&returnUrl={Uri.EscapeDataString(request.ReturnUrl)}";

        return Task.FromResult(new PaymentIntentResult(true, redirectUrl, txId, null));
    }

    public string ComputeSignature(string payload)
    {
        var key = Encoding.UTF8.GetBytes(EffectiveSecret);
        var data = Encoding.UTF8.GetBytes(payload ?? string.Empty);
        var hash = HMACSHA256.HashData(key, data);
        return Convert.ToHexStringLower(hash);
    }

    public bool VerifyWebhookSignature(string payload, string hmacHeader)
    {
        if (string.IsNullOrWhiteSpace(hmacHeader) || string.IsNullOrWhiteSpace(payload))
            return false;

        var expected = ComputeSignature(payload);
        var actualBytes = Encoding.UTF8.GetBytes(hmacHeader.Trim().ToLowerInvariant());
        var expectedBytes = Encoding.UTF8.GetBytes(expected);

        return actualBytes.Length == expectedBytes.Length
            && CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }

    public PaymentWebhookResult ParseWebhook(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var root = doc.RootElement;
            var txId = root.TryGetProperty("providerTransactionId", out var txEl) ? txEl.GetString() ?? string.Empty : string.Empty;
            var isPaid = root.TryGetProperty("isPaid", out var paidEl) && paidEl.GetBoolean();
            var amount = root.TryGetProperty("amount", out var amtEl) ? amtEl.GetDecimal() : 0m;
            return new PaymentWebhookResult(!string.IsNullOrWhiteSpace(txId), txId, isPaid, amount);
        }
        catch
        {
            return new PaymentWebhookResult(false, string.Empty, false, 0m);
        }
    }

    public Task<bool> QueryTransactionStatusAsync(string providerTransactionId, CancellationToken ct = default)
        => Task.FromResult(!string.IsNullOrWhiteSpace(providerTransactionId));
}

public class PaymobPaymentGateway : IPaymentGateway
{
    private const string BaseUrl = "https://accept.paymob.com/api";
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<PaymobOptions> _options;

    public PaymobPaymentGateway(IHttpClientFactory httpClientFactory, IOptions<PaymobOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options;
    }

    public async Task<PaymentIntentResult> CreatePaymentIntentAsync(PaymentIntentRequest request, CancellationToken ct = default)
    {
        var cfg = _options.Value;
        if (string.IsNullOrWhiteSpace(cfg.ApiKey) || string.IsNullOrWhiteSpace(cfg.IntegrationId) || string.IsNullOrWhiteSpace(cfg.IframeId))
        {
            return new PaymentIntentResult(false, null, null, "Paymob sandbox credentials are not configured.");
        }

        var client = _httpClientFactory.CreateClient("Paymob");
        var merchantOrderId = $"SC-{request.SubscriptionId}-{Guid.NewGuid():N}"[..24];
        var amountCents = (int)Math.Round(request.Amount * 100m, MidpointRounding.AwayFromZero);

        var authRes = await client.PostAsJsonAsync($"{BaseUrl}/auth/tokens", new { api_key = cfg.ApiKey }, ct);
        if (!authRes.IsSuccessStatusCode)
            return new PaymentIntentResult(false, null, null, "Failed to authenticate with Paymob sandbox.");

        var authJson = await authRes.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var token = authJson.GetProperty("token").GetString() ?? string.Empty;

        var orderRes = await client.PostAsJsonAsync($"{BaseUrl}/ecommerce/orders", new
        {
            auth_token = token,
            delivery_needed = false,
            amount_cents = amountCents,
            currency = request.Currency,
            merchant_order_id = merchantOrderId,
            items = Array.Empty<object>()
        }, ct);

        if (!orderRes.IsSuccessStatusCode)
            return new PaymentIntentResult(false, null, null, "Failed to register Paymob sandbox order.");

        var orderJson = await orderRes.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var orderId = orderJson.GetProperty("id").GetInt64();

        var keyRes = await client.PostAsJsonAsync($"{BaseUrl}/acceptance/payment_keys", new
        {
            auth_token = token,
            amount_cents = amountCents,
            expiration = 3600,
            order_id = orderId,
            currency = request.Currency,
            integration_id = int.Parse(cfg.IntegrationId),
            billing_data = new
            {
                first_name = request.CustomerName,
                last_name = "Parent",
                email = request.CustomerEmail,
                phone_number = string.IsNullOrWhiteSpace(request.CustomerPhone) ? "+201000000000" : request.CustomerPhone,
                apartment = "NA",
                floor = "NA",
                street = "NA",
                building = "NA",
                shipping_method = "NA",
                postal_code = "NA",
                city = "Cairo",
                country = "EG",
                state = "Cairo"
            }
        }, ct);

        if (!keyRes.IsSuccessStatusCode)
            return new PaymentIntentResult(false, null, null, "Failed to obtain Paymob payment key.");

        var keyJson = await keyRes.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        var paymentToken = keyJson.GetProperty("token").GetString() ?? string.Empty;
        var iframeUrl = $"https://accept.paymob.com/api/acceptance/iframes/{cfg.IframeId}?payment_token={Uri.EscapeDataString(paymentToken)}";

        return new PaymentIntentResult(true, iframeUrl, merchantOrderId, null);
    }

    public bool VerifyWebhookSignature(string payload, string hmacHeader)
    {
        var secret = _options.Value.HmacSecret;
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(hmacHeader) || string.IsNullOrWhiteSpace(payload))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (!doc.RootElement.TryGetProperty("obj", out var obj))
                return false;

            // Paymob HMAC-SHA512 concatenation of canonical fields
            string Str(JsonElement el, string prop) =>
                el.TryGetProperty(prop, out var v) ? (v.ValueKind == JsonValueKind.True ? "true" : v.ValueKind == JsonValueKind.False ? "false" : v.ToString()) : string.Empty;

            var order = obj.TryGetProperty("order", out var o) ? o : default;
            var sourceData = obj.TryGetProperty("source_data", out var sd) ? sd : default;

            var concatenated = string.Concat(
                Str(obj, "amount_cents"),
                Str(obj, "created_at"),
                Str(obj, "currency"),
                Str(obj, "error_occured"),
                Str(obj, "has_parent_transaction"),
                Str(obj, "id"),
                Str(obj, "integration_id"),
                Str(obj, "is_3d_secure"),
                Str(obj, "is_auth"),
                Str(obj, "is_capture"),
                Str(obj, "is_refunded"),
                Str(obj, "is_standalone_payment"),
                Str(obj, "is_voided"),
                Str(order, "id"),
                Str(obj, "owner"),
                Str(obj, "pending"),
                Str(sourceData, "pan"),
                Str(sourceData, "sub_type"),
                Str(sourceData, "type"),
                Str(obj, "success"));

            var key = Encoding.UTF8.GetBytes(secret);
            var hash = HMACSHA512.HashData(key, Encoding.UTF8.GetBytes(concatenated));
            var expected = Convert.ToHexStringLower(hash);
            var actualBytes = Encoding.UTF8.GetBytes(hmacHeader.Trim().ToLowerInvariant());
            var expectedBytes = Encoding.UTF8.GetBytes(expected);

            return actualBytes.Length == expectedBytes.Length
                && CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch
        {
            return false;
        }
    }

    public PaymentWebhookResult ParseWebhook(string payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            var obj = doc.RootElement.GetProperty("obj");
            var order = obj.GetProperty("order");
            var txId = order.TryGetProperty("merchant_order_id", out var m) && !string.IsNullOrWhiteSpace(m.GetString())
                ? m.GetString()!
                : obj.GetProperty("id").ToString();
            var success = obj.TryGetProperty("success", out var s) && s.GetBoolean();
            var amountCents = obj.TryGetProperty("amount_cents", out var a) ? a.GetDecimal() : 0m;
            return new PaymentWebhookResult(!string.IsNullOrWhiteSpace(txId), txId, success, decimal.Round(amountCents / 100m, 2));
        }
        catch
        {
            return new PaymentWebhookResult(false, string.Empty, false, 0m);
        }
    }

    public Task<bool> QueryTransactionStatusAsync(string providerTransactionId, CancellationToken ct = default)
        => Task.FromResult(!string.IsNullOrWhiteSpace(providerTransactionId));
}

public class ConfigurablePaymentGateway : IPaymentGateway
{
    private readonly IOptions<PaymobOptions> _options;
    private readonly MockPaymentGateway _mock;
    private readonly PaymobPaymentGateway _paymob;

    public ConfigurablePaymentGateway(
        IOptions<PaymobOptions> options,
        MockPaymentGateway mock,
        PaymobPaymentGateway paymob)
    {
        _options = options;
        _mock = mock;
        _paymob = paymob;
    }

    private IPaymentGateway Active =>
        _options.Value.UseMock || string.IsNullOrWhiteSpace(_options.Value.ApiKey)
            ? _mock
            : _paymob;

    public Task<PaymentIntentResult> CreatePaymentIntentAsync(PaymentIntentRequest request, CancellationToken ct = default)
        => Active.CreatePaymentIntentAsync(request, ct);

    public bool VerifyWebhookSignature(string payload, string hmacHeader)
        => Active.VerifyWebhookSignature(payload, hmacHeader);

    public PaymentWebhookResult ParseWebhook(string payload)
        => Active.ParseWebhook(payload);

    public Task<bool> QueryTransactionStatusAsync(string providerTransactionId, CancellationToken ct = default)
        => Active.QueryTransactionStatusAsync(providerTransactionId, ct);
}
