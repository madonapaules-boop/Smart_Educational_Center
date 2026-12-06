using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: AttendanceController with session list, manual sheet upsert,
//              QR browser-camera scanner + JSON check-in endpoint, history/rates,
//              and absence report.
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class AttendanceController : Controller
{
    private readonly IAttendanceService _attendanceService;
    private readonly IOwnershipService _ownership;

    public AttendanceController(IAttendanceService attendanceService, IOwnershipService ownership)
    {
        _attendanceService = attendanceService;
        _ownership = ownership;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? groupId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = PagedResult<AttendanceSessionSummaryDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Student) || User.IsInRole(RoleNames.Parent))
        {
            return RedirectToAction(nameof(History), new { groupId, fromDate, toDate });
        }

        var result = await _attendanceService.GetSessionsPagedAsync(groupId, fromDate, toDate, page, pageSize, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var canTake = User.IsInRole(RoleNames.Admin)
            || User.IsInRole(RoleNames.Teacher)
            || (User.IsInRole(RoleNames.Assistant) && await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanTakeAttendance, ct));

        return View(new AttendanceIndexViewModel
        {
            Sessions = result.Data!,
            GroupId = groupId,
            FromDate = fromDate,
            ToDate = toDate,
            GroupOptions = await _attendanceService.GetAccessibleGroupOptionsAsync(ct),
            CanTakeAttendance = canTake
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> Take(int sessionId, CancellationToken ct = default)
    {
        var result = await _attendanceService.GetAttendanceSheetAsync(sessionId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var sheet = result.Data!;
        return View(new AttendanceTakeViewModel
        {
            SessionId = sheet.SessionId,
            GroupId = sheet.GroupId,
            GroupName = sheet.GroupName,
            CourseName = sheet.CourseName,
            StartAtUtc = sheet.StartAtUtc,
            EndAtUtc = sheet.EndAtUtc,
            SessionStatus = sheet.SessionStatus,
            Rows = sheet.Rows.Select(r => new AttendanceTakeRowViewModel
            {
                StudentId = r.StudentId,
                StudentCode = r.StudentCode,
                FullName = r.FullName,
                Status = r.Status ?? AttendanceStatus.Present,
                CheckedInAtUtc = r.CheckedInAtUtc,
                Notes = r.Notes
            }).ToList()
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Take(AttendanceTakeViewModel model, CancellationToken ct = default)
    {
        var dto = new ManualAttendanceSaveDto
        {
            SessionId = model.SessionId,
            Items = model.Rows.Select(r => new AttendanceMarkItemDto
            {
                StudentId = r.StudentId,
                Status = r.Status,
                Notes = r.Notes
            }).ToList()
        };

        var result = await _attendanceService.SaveManualAttendanceAsync(dto, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to save attendance.";
            return RedirectToAction(nameof(Take), new { sessionId = model.SessionId });
        }

        TempData["Success"] = result.Data > 0
            ? $"تم حفظ الحضور وتجهيز {result.Data} تنبيه غياب لأولياء الأمور."
            : "تم حفظ الحضور بنجاح.";

        return RedirectToAction(nameof(Take), new { sessionId = model.SessionId });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> QrScanner(int? sessionId = null, CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant)
            && !await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanTakeAttendance, ct))
        {
            return StatusCode(403);
        }

        var options = await _attendanceService.GetCheckInSessionOptionsAsync(ct);
        var selected = sessionId ?? (options.Count > 0 ? options[0].Id : (int?)null);

        return View(new QrScannerViewModel
        {
            SelectedSessionId = selected,
            SessionOptions = options
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QrCheckIn([FromBody] QrCheckInRequestViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(new { status = "InvalidQr", message = "Invalid session or QR token." });
        }

        var result = await _attendanceService.CheckInByQrAsync(model.SessionId, model.QrToken, ct);
        if (!result.Succeeded)
        {
            return result.FailureKind switch
            {
                FailureKind.Forbidden => StatusCode(403, new { status = "Forbidden", message = result.ErrorMessage }),
                FailureKind.NotFound => NotFound(new { status = "NotFound", message = result.ErrorMessage }),
                _ => BadRequest(new { status = "Error", message = result.ErrorMessage })
            };
        }

        var outcome = result.Data!;
        if (outcome.Status is "InvalidQr" or "NotEnrolled" or "SessionUnavailable")
        {
            return BadRequest(new
            {
                status = outcome.Status,
                studentName = outcome.StudentName,
                message = outcome.Message
            });
        }

        return Ok(new
        {
            status = outcome.Status,
            studentName = outcome.StudentName,
            existingStatus = outcome.ExistingStatus?.ToString(),
            timestamp = outcome.TimestampUtc.HasValue ? CairoTimeHelper.Format(outcome.TimestampUtc.Value) : null,
            message = outcome.Message
        });
    }

    [HttpGet]
    public async Task<IActionResult> History(
        int? groupId = null,
        int? studentId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = PagedResult<AttendanceHistoryRowDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var historyRes = await _attendanceService.GetHistoryPagedAsync(groupId, studentId, fromDate, toDate, page, pageSize, ct);
        var mapped = ControllerResultHelper.MapFailure(this, historyRes);
        if (mapped != null) return mapped;

        var ratesRes = await _attendanceService.GetRatesAsync(groupId, studentId, fromDate, toDate, ct);
        var ratesMapped = ControllerResultHelper.MapFailure(this, ratesRes);
        if (ratesMapped != null) return ratesMapped;

        return View(new AttendanceHistoryViewModel
        {
            History = historyRes.Data!,
            Rates = ratesRes.Data!,
            GroupId = groupId,
            StudentId = studentId,
            FromDate = fromDate,
            ToDate = toDate,
            GroupOptions = await _attendanceService.GetAccessibleGroupOptionsAsync(ct),
            IsStudentOrParentView = User.IsInRole(RoleNames.Student) || User.IsInRole(RoleNames.Parent)
        });
    }

    [Authorize(Roles = RoleNames.Staff)]
    [HttpGet]
    public async Task<IActionResult> AbsenceReport(
        int? groupId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = PagedResult<AbsenceReportRowDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var result = await _attendanceService.GetAbsenceReportPagedAsync(groupId, fromDate, toDate, page, pageSize, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(new AbsenceReportViewModel
        {
            Results = result.Data!,
            GroupId = groupId,
            FromDate = fromDate,
            ToDate = toDate,
            GroupOptions = await _attendanceService.GetAccessibleGroupOptionsAsync(ct)
        });
    }
}
