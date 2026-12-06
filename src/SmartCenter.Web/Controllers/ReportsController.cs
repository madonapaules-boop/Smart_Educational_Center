using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: ReportsController providing Financial, Attendance, and Performance
//              reports with PDF (QuestPDF) and Excel (ClosedXML) exports (FR42),
//              plus Student Progress Report PDF for Parents (FR43, UC-16).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;
    private readonly IPdfService _pdfService;
    private readonly IOwnershipService _ownership;

    public ReportsController(
        IReportService reportService,
        IPdfService pdfService,
        IOwnershipService ownership)
    {
        _reportService = reportService;
        _pdfService = pdfService;
        _ownership = ownership;
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant)
            && !await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanViewReports, ct))
        {
            return View("~/Views/Shared/Error403.cshtml");
        }

        ViewData["CanViewFinancial"] = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Assistant);
        return View();
    }

    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Assistant)]
    [HttpGet]
    public async Task<IActionResult> Financial(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? groupId = null,
        CancellationToken ct = default)
    {
        var result = await _reportService.GetFinancialReportAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage;
            return RedirectToAction(nameof(Index));
        }

        return View(new FinancialReportViewModel
        {
            Report = result.Data!,
            GroupOptions = await _reportService.GetAccessibleGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Assistant)]
    [HttpGet]
    public async Task<IActionResult> ExportFinancialExcel(DateTime? fromDate = null, DateTime? toDate = null, int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.ExportFinancialExcelAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return File(result.Data!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Financial-Report.xlsx");
    }

    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Assistant)]
    [HttpGet]
    public async Task<IActionResult> ExportFinancialPdf(DateTime? fromDate = null, DateTime? toDate = null, int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.GetFinancialReportAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var pdf = await _pdfService.GenerateFinancialReportPdfAsync(result.Data!, ct);
        return File(pdf, "application/pdf", "Financial-Report.pdf");
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> Attendance(
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int? groupId = null,
        CancellationToken ct = default)
    {
        var result = await _reportService.GetAttendanceReportAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage;
            return RedirectToAction(nameof(Index));
        }

        return View(new AttendanceReportFilterViewModel
        {
            Report = result.Data!,
            GroupOptions = await _reportService.GetAccessibleGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> ExportAttendanceExcel(DateTime? fromDate = null, DateTime? toDate = null, int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.ExportAttendanceExcelAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return File(result.Data!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Attendance-Report.xlsx");
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> ExportAttendancePdf(DateTime? fromDate = null, DateTime? toDate = null, int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.GetAttendanceReportAsync(fromDate, toDate, groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var pdf = await _pdfService.GenerateAttendanceReportPdfAsync(result.Data!, ct);
        return File(pdf, "application/pdf", "Attendance-Report.pdf");
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> Performance(int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.GetPerformanceReportAsync(groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(new PerformanceReportViewModel
        {
            Report = result.Data!,
            GroupOptions = await _reportService.GetAccessibleGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> ExportPerformanceExcel(int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.ExportPerformanceExcelAsync(groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return File(result.Data!, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Performance-Report.xlsx");
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> ExportPerformancePdf(int? groupId = null, CancellationToken ct = default)
    {
        var result = await _reportService.GetPerformanceReportAsync(groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var pdf = await _pdfService.GeneratePerformanceReportPdfAsync(result.Data!, ct);
        return File(pdf, "application/pdf", "Performance-Report.pdf");
    }

    [Authorize(Roles = RoleNames.Admin + "," + RoleNames.Teacher + "," + RoleNames.Parent + "," + RoleNames.Student)]
    [HttpGet]
    public async Task<IActionResult> StudentProgressPdf(int studentId, CancellationToken ct = default)
    {
        try
        {
            var pdfBytes = await _pdfService.GenerateStudentProgressReportAsync(studentId, ct);
            return File(pdfBytes, "application/pdf", $"Student-Progress-{studentId}.pdf");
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
}
