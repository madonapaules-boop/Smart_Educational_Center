using System.Globalization;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;

namespace SmartCenter.Web.Helpers;

public static class CairoTimeHelper
{
    private static readonly TimeZoneInfo CairoTz = ResolveCairoTimeZone();

    private static TimeZoneInfo ResolveCairoTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Egypt Standard Time"); }
        catch
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo"); }
            catch { return TimeZoneInfo.Utc; }
        }
    }

    public static DateTime ToCairo(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, CairoTz);
    }

    public static string Format(DateTime utcDateTime, string format = "yyyy-MM-dd HH:mm")
    {
        return ToCairo(utcDateTime).ToString(format, CultureInfo.CurrentUICulture);
    }
}

public static class CurrencyHelper
{
    public static string Format(decimal amount, string currencyLabel = "EGP")
    {
        return $"{currencyLabel} {amount:N2}";
    }
}

public static class UploadValidationHelper
{
    public static async Task<(bool Ok, string? RelativePath, string? Error)> SaveValidatedFileAsync(
        IFormFile file,
        string webRootPath,
        string category,
        UploadOptions options,
        bool imageOnly,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            return (false, null, "No file uploaded.");

        if (file.Length > options.MaxFileSizeBytes)
            return (false, null, $"File exceeds maximum size of {options.MaxFileSizeBytes / (1024 * 1024)} MB.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var allowed = imageOnly ? options.AllowedImageExtensions : options.AllowedDocumentExtensions;

        if (string.IsNullOrWhiteSpace(ext) || !allowed.Contains(ext, StringComparer.OrdinalIgnoreCase))
            return (false, null, "File extension is not allowed.");

        if (imageOnly && !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return (false, null, "Invalid image content type.");

        var folder = Path.Combine(webRootPath, "uploads", category);
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew);
        await file.CopyToAsync(stream, ct);

        return (true, $"/uploads/{category}/{fileName}", null);
    }
}
