using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.1 | Owner: Notifications/Parent/Pay | Status: DONE
// What exists: MailKit SMTP implementation of IEmailSender using SmtpOptions.
//              Safely logs and skips network call when Smtp:Host is unconfigured
//              so offline/demo runs never fail.
// ═══════════════════════════════════════════════════════════════════════════
public class MailKitEmailSender : IEmailSender
{
    private readonly IOptions<SmtpOptions> _options;
    private readonly ILogger<MailKitEmailSender> _logger;

    public MailKitEmailSender(IOptions<SmtpOptions> options, ILogger<MailKitEmailSender> logger)
    {
        _options = options;
        _logger = logger;
    }

    public async Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
            return;

        var cfg = _options.Value;
        if (string.IsNullOrWhiteSpace(cfg.Host))
        {
            _logger.LogInformation("SMTP host not configured; skipping network send to {Recipient} ({Subject})", toEmail, subject);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(
            string.IsNullOrWhiteSpace(cfg.FromName) ? "Smart Educational Center" : cfg.FromName,
            string.IsNullOrWhiteSpace(cfg.FromEmail) ? "no-reply@smartcenter.local" : cfg.FromEmail));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        var secureOption = cfg.UseSsl ? SecureSocketOptions.StartTlsWhenAvailable : SecureSocketOptions.None;
        await client.ConnectAsync(cfg.Host, cfg.Port, secureOption, ct);

        if (!string.IsNullOrWhiteSpace(cfg.User) && !string.IsNullOrWhiteSpace(cfg.Password))
        {
            await client.AuthenticateAsync(cfg.User, cfg.Password, ct);
        }

        await client.SendAsync(message, ct);
        await client.DisconnectAsync(true, ct);
    }
}
