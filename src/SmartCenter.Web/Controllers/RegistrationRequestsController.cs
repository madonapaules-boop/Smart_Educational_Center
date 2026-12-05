using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Admin Registration Requests approval/rejection controller.
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class RegistrationRequestsController : Controller
{
    private readonly IRegistrationRequestService _service;

    public RegistrationRequestsController(IRegistrationRequestService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        RegistrationStatus? status = null,
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<RegistrationRequestListDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _service.GetRequestsAsync(status, search, page, pageSize, ct);
        return View(new RegistrationRequestsIndexViewModel
        {
            Results = results,
            StatusFilter = status,
            Search = search
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Approve(int id, RoleName assignedRole, CancellationToken ct)
    {
        var resetTemplate = $"{Request.Scheme}://{Request.Host}/Account/ResetPassword?email={{email}}&token={{token}}";
        var result = await _service.ApproveAsync(id, assignedRole, resetTemplate, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت الموافقة على الطلب وإنشاء الحساب وإرسال رابط تعيين كلمة المرور."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(int id, CancellationToken ct)
    {
        var result = await _service.RejectAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم رفض الطلب."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }
}
