using System.Globalization;
using Microsoft.AspNetCore.Http;
using SmartCenter.BLL.Common;

namespace SmartCenter.Web.Helpers;

public static class CairoTimeHelper
{
    public static DateTime ToCairo(DateTime utcDateTime) => CairoTimeConverter.ToCairo(utcDateTime);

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
    private static readonly HashSet<string> DisallowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/x-msdownload",
        "application/x-dosexec",
        "application/x-sh",
        "application/javascript",
        "text/javascript",
        "text/html",
        "application/xhtml+xml",
        "image/svg+xml"
    };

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

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        var allowed = imageOnly ? options.AllowedImageExtensions : options.AllowedDocumentExtensions;

        if (string.IsNullOrWhiteSpace(ext) || !allowed.Contains(ext, StringComparer.OrdinalIgnoreCase))
            return (false, null, "File extension is not allowed.");

        var normalizedMime = (file.ContentType ?? string.Empty).Split(';')[0].Trim();
        if (string.IsNullOrWhiteSpace(normalizedMime) || DisallowedContentTypes.Contains(normalizedMime))
            return (false, null, "File content type is not allowed.");

        if (imageOnly && !normalizedMime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return (false, null, "Invalid image content type.");

        var folder = Path.Combine(webRootPath, "uploads", category);
        Directory.CreateDirectory(folder);

        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, fileName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew);
        await file.CopyToAsync(stream, ct);

        return (true, $"/uploads/{category}/{fileName}", null);
    }

    public static async Task<(bool Ok, string? RelativePath, string? Error)> SaveValidatedLearningFileAsync(
        IFormFile file,
        string webRootPath,
        string category,
        UploadOptions options,
        CancellationToken ct = default)
    {
        if (file == null || file.Length == 0)
            return (false, null, "No file uploaded.");

        await using var stream = file.OpenReadStream();
        return await LearningUploadStorage.SaveValidatedLearningFileAsync(
            stream,
            file.Length,
            file.FileName,
            file.ContentType,
            webRootPath,
            category,
            options,
            ct);
    }

    public static (bool Exists, string PhysicalPath, string ContentType) ResolveSafeUploadFile(
        string webRootPath,
        string relativePath) =>
        LearningUploadStorage.ResolveSafeUploadFile(webRootPath, relativePath);
}
