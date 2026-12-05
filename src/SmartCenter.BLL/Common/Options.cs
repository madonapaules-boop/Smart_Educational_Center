using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Common;

public class AiOptions
{
    public const string SectionName = "AI";
    public AiMode Mode { get; set; } = AiMode.Local;
    public string Provider { get; set; } = "Gemini";
    public string? ApiKey { get; set; }
    public int AttendanceWindowSessions { get; set; } = 8;
}

public class SmtpOptions
{
    public const string SectionName = "Smtp";
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string User { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromName { get; set; } = "Smart Educational Center";
    public string FromEmail { get; set; } = "no-reply@smartcenter.local";
    public bool UseSsl { get; set; } = true;
}

public class UploadOptions
{
    public const string SectionName = "UploadOptions";
    public long MaxFileSizeBytes { get; set; } = 10 * 1024 * 1024;
    public string[] AllowedImageExtensions { get; set; } = [".png", ".jpg", ".jpeg", ".webp"];
    public string[] AllowedDocumentExtensions { get; set; } = [".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xlsx", ".txt"];
}

public class PaymobOptions
{
    public const string SectionName = "Paymob";
    public bool UseMock { get; set; } = true;
    public string ApiKey { get; set; } = string.Empty;
    public string HmacSecret { get; set; } = string.Empty;
    public string IntegrationId { get; set; } = string.Empty;
    public string IframeId { get; set; } = string.Empty;
}
