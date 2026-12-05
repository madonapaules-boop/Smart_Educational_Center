using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Admin Users & Roles management (activate/deactivate, soft delete/restore,
//              and Assistant configurable permissions).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class UsersController : Controller
{
    private readonly IUserManagementService _userService;

    public UsersController(IUserManagementService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search,
        string? roleFilter,
        bool includeDeleted = false,
        int page = 1,
        int pageSize = PagedResult<UserListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _userService.GetUsersAsync(search, roleFilter, includeDeleted, page, pageSize, ct);
        return View(new UsersIndexViewModel
        {
            Results = results,
            Search = search,
            RoleFilter = roleFilter,
            IncludeDeleted = includeDeleted
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(string userId, bool isActive, CancellationToken ct)
    {
        var result = await _userService.SetActiveAsync(userId, isActive, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? (isActive ? "تم تفعيل الحساب." : "تم تعطيل الحساب.")
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SoftDelete(string userId, CancellationToken ct)
    {
        var result = await _userService.SoftDeleteAsync(userId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم الحذف المؤقت للحساب."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(string userId, CancellationToken ct)
    {
        var result = await _userService.RestoreAsync(userId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت استعادة الحساب بنجاح."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index), new { includeDeleted = true });
    }

    [HttpGet]
    public async Task<IActionResult> AssistantPermissions(string userId, CancellationToken ct)
    {
        var result = await _userService.GetAssistantPermissionsAsync(userId, ct);
        if (!result.Succeeded || result.Data == null)
        {
            TempData["Error"] = result.ErrorMessage ?? "Assistant not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(new AssistantPermissionsViewModel
        {
            UserId = result.Data.UserId,
            CanTakeAttendance = result.Data.CanTakeAttendance,
            CanRecordPayments = result.Data.CanRecordPayments,
            CanViewStudents = result.Data.CanViewStudents,
            CanManageSchedule = result.Data.CanManageSchedule,
            CanViewReports = result.Data.CanViewReports
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssistantPermissions(AssistantPermissionsViewModel model, CancellationToken ct)
    {
        var result = await _userService.UpdateAssistantPermissionsAsync(new AssistantPermissionUpdateDto
        {
            UserId = model.UserId,
            CanTakeAttendance = model.CanTakeAttendance,
            CanRecordPayments = model.CanRecordPayments,
            CanViewStudents = model.CanViewStudents,
            CanManageSchedule = model.CanManageSchedule,
            CanViewReports = model.CanViewReports
        }, ct);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تحديث صلاحيات المساعد."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }
}
