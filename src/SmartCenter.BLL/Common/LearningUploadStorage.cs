namespace SmartCenter.BLL.Common;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: BR-15 file validation (extension, MIME content-type, max size,
//              randomized filenames) and path-traversal-safe upload resolution
//              for Lectures and AssignmentSubmissions.
// ═══════════════════════════════════════════════════════════════════════════
public static class LearningUploadStorage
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

    private static readonly Dictionary<string, string> ExtensionMimeMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".doc"] = "application/msword",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".ppt"] = "application/vnd.ms-powerpoint",
        [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"] = "text/plain",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp"
    };

    public static async Task<(bool Ok, string? RelativePath, string? Error)> SaveValidatedLearningFileAsync(
        Stream? content,
        long length,
        string fileName,
        string? contentType,
        string webRootPath,
        string category,
        UploadOptions options,
        CancellationToken ct = default)
    {
        if (content == null || length <= 0)
            return (false, null, "No file uploaded.");

        if (length > options.MaxFileSizeBytes)
            return (false, null, $"File exceeds maximum size of {Math.Max(1, options.MaxFileSizeBytes / (1024 * 1024))} MB.");

        var ext = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var allowed = options.AllowedDocumentExtensions
            .Concat(options.AllowedImageExtensions)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (string.IsNullOrWhiteSpace(ext) || !allowed.Contains(ext, StringComparer.OrdinalIgnoreCase))
            return (false, null, "File extension is not allowed.");

        var normalizedMime = (contentType ?? string.Empty).Split(';')[0].Trim();
        if (string.IsNullOrWhiteSpace(normalizedMime) || DisallowedContentTypes.Contains(normalizedMime))
            return (false, null, "File content type is not allowed.");

        var isImageExt = options.AllowedImageExtensions.Contains(ext, StringComparer.OrdinalIgnoreCase);
        if (isImageExt && !normalizedMime.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return (false, null, "Invalid image content type.");

        var folder = Path.Combine(webRootPath, "uploads", category);
        Directory.CreateDirectory(folder);

        var randomName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(folder, randomName);

        await using var outStream = new FileStream(fullPath, FileMode.CreateNew);
        await content.CopyToAsync(outStream, ct);

        return (true, $"/uploads/{category}/{randomName}", null);
    }

    public static (bool Exists, string PhysicalPath, string ContentType) ResolveSafeUploadFile(
        string webRootPath,
        string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return (false, string.Empty, "application/octet-stream");

        var trimmed = relativePath.TrimStart('/', '\\').Replace('/', Path.DirectorySeparatorChar);
        var uploadsRoot = Path.GetFullPath(Path.Combine(webRootPath, "uploads"));
        var candidate = Path.GetFullPath(Path.Combine(webRootPath, trimmed));

        if (!candidate.StartsWith(uploadsRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return (false, string.Empty, "application/octet-stream");

        if (!File.Exists(candidate))
            return (false, string.Empty, "application/octet-stream");

        var ext = Path.GetExtension(candidate);
        var mime = ExtensionMimeMap.GetValueOrDefault(ext, "application/octet-stream");
        return (true, candidate, mime);
    }
}
