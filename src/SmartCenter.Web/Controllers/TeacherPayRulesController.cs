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
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: TeacherPayRulesController (Admin CRUD for TeacherPayRule and
//              period-based Teacher Payout Report, FR35).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class TeacherPayRulesController : Controller
{
    private readonly ITeacherPayService _teacherPayService;

    public TeacherPayRulesController(ITeacherPayService teacherPayService)
    {
        _teacherPayService = teacherPayService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? teacherId = null,
        TeacherPayType? type = null,
        int page = 1,
        int pageSize = PagedResult<TeacherPayRuleListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _teacherPayService.GetRulesPagedAsync(search, teacherId, type, page, pageSize, ct);
        return View(new TeacherPayRulesIndexViewModel
        {
            Results = results,
            Search = search,
            TeacherId = teacherId,
            Type = type,
            TeacherOptions = await _teacherPayService.GetTeacherOptionsAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct = default)
    {
        return View(new TeacherPayRuleFormViewModel
        {
            Type = TeacherPayType.Percentage,
            TeacherOptions = await _teacherPayService.GetTeacherOptionsAsync(ct),
            GroupOptions = await _teacherPayService.GetGroupOptionsAsync(ct)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeacherPayRuleFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        var result = await _teacherPayService.CreateRuleAsync(new TeacherPayRuleFormDto
        {
            TeacherId = model.TeacherId,
            GroupId = model.GroupId,
            Type = model.Type,
            Value = model.Value
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create rule.");
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] = "تم إضافة قاعدة مستحقات المدرس. / Teacher pay rule created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _teacherPayService.GetRuleForEditAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        var model = new TeacherPayRuleFormViewModel
        {
            Id = d.Id,
            TeacherId = d.TeacherId,
            GroupId = d.GroupId,
            Type = d.Type,
            Value = d.Value
        };
        await PopulateOptionsAsync(model, ct);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TeacherPayRuleFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        var result = await _teacherPayService.UpdateRuleAsync(new TeacherPayRuleFormDto
        {
            Id = model.Id,
            TeacherId = model.TeacherId,
            GroupId = model.GroupId,
            Type = model.Type,
            Value = model.Value
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update rule.");
            await PopulateOptionsAsync(model, ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث قاعدة المستحقات. / Teacher pay rule updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _teacherPayService.DeleteRuleAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف قاعدة المستحقات. / Teacher pay rule deleted."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> PayoutReport(
        DateTime? fromDateCairo = null,
        DateTime? toDateCairo = null,
        int? teacherId = null,
        CancellationToken ct = default)
    {
        var result = await _teacherPayService.GetPayoutReportAsync(fromDateCairo, toDateCairo, teacherId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var report = result.Data!;
        return View(new TeacherPayoutReportViewModel
        {
            FromDateCairo = report.FromDateCairo,
            ToDateCairo = report.ToDateCairo,
            TeacherId = teacherId,
            TeacherOptions = await _teacherPayService.GetTeacherOptionsAsync(ct),
            Report = report
        });
    }

    private async Task PopulateOptionsAsync(TeacherPayRuleFormViewModel model, CancellationToken ct)
    {
        model.TeacherOptions = await _teacherPayService.GetTeacherOptionsAsync(ct);
        model.GroupOptions = await _teacherPayService.GetGroupOptionsAsync(ct);
    }
}
