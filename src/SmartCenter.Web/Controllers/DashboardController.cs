using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: Role-routing DashboardController serving dedicated dashboards for
//              Admin, Teacher, Assistant, Student, and Parent (FR41, Part 4.1–4.5).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard)
    {
        _dashboard = dashboard;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Admin))
        {
            var res = await _dashboard.GetAdminDashboardAsync(ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            return mapped ?? View("Admin", res.Data!);
        }

        if (User.IsInRole(RoleNames.Teacher))
        {
            var res = await _dashboard.GetTeacherDashboardAsync(ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            return mapped ?? View("Teacher", res.Data!);
        }

        if (User.IsInRole(RoleNames.Assistant))
        {
            var res = await _dashboard.GetAssistantDashboardAsync(ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            return mapped ?? View("Assistant", res.Data!);
        }

        if (User.IsInRole(RoleNames.Student))
        {
            var res = await _dashboard.GetStudentDashboardAsync(ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            return mapped ?? View("Student", res.Data!);
        }

        if (User.IsInRole(RoleNames.Parent))
        {
            var res = await _dashboard.GetParentDashboardAsync(ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            return mapped ?? View("Parent", res.Data!);
        }

        return View();
    }
}
