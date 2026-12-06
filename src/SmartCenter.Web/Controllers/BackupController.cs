using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: Admin-only BackupController exporting database tables as ZIP
//              archive with AuditLog recording (FR52, UC-20, Part 5.7).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class BackupController : Controller
{
    private readonly IBackupService _backupService;

    public BackupController(IBackupService backupService)
    {
        _backupService = backupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var logs = await _backupService.GetRecentBackupLogsAsync(10, ct);
        return View(new BackupIndexViewModel { RecentExports = logs });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Export(CancellationToken ct = default)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var result = await _backupService.ExportDatabaseBackupAsync(ip, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded || result.Data == null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to export database backup.";
            return RedirectToAction(nameof(Index));
        }

        return File(result.Data.ZipBytes, "application/zip", result.Data.FileName);
    }
}
