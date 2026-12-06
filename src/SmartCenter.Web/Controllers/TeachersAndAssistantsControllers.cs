using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize(Roles = RoleNames.AdminOrTeacher)]
public class TeachersController : Controller
{
    private readonly ITeacherService _teacherService;

    public TeachersController(ITeacherService teacherService)
    {
        _teacherService = teacherService;
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = PagedResult<TeacherListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _teacherService.GetPagedAsync(search, isActive, page, pageSize, ct);
        return View(new TeachersIndexViewModel { Results = results, Search = search, IsActive = isActive });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _teacherService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;
        return View(result.Data);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult Create() => View(new TeacherCreateViewModel());

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeacherCreateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _teacherService.CreateAsync(new TeacherCreateDto
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            Specialization = model.Specialization,
            Password = model.Password
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create teacher.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة المدرس بنجاح.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _teacherService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var t = result.Data!;
        return View(new TeacherEditViewModel
        {
            Id = t.Id,
            FullName = t.FullName,
            Phone = t.Phone,
            Specialization = t.Specialization,
            IsActive = t.IsActive
        });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(TeacherEditViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _teacherService.UpdateAsync(new TeacherUpdateDto
        {
            Id = model.Id,
            FullName = model.FullName,
            Phone = model.Phone,
            Specialization = model.Specialization,
            IsActive = model.IsActive
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update teacher.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات المدرس.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }
}

[Authorize(Roles = RoleNames.Admin)]
public class AssistantsController : Controller
{
    private readonly IAssistantService _assistantService;

    public AssistantsController(IAssistantService assistantService)
    {
        _assistantService = assistantService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<AssistantListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _assistantService.GetPagedAsync(search, page, pageSize, ct);
        return View(new AssistantsIndexViewModel { Results = results, Search = search });
    }

    [HttpGet]
    public IActionResult Create() => View(new AssistantCreateViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssistantCreateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _assistantService.CreateAsync(new AssistantCreateDto
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            Password = model.Password,
            CanTakeAttendance = model.CanTakeAttendance,
            CanRecordPayments = model.CanRecordPayments,
            CanViewStudents = model.CanViewStudents,
            CanManageSchedule = model.CanManageSchedule,
            CanViewReports = model.CanViewReports
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create assistant.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة المساعد وصلاحياته بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _assistantService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var a = result.Data!;
        return View(new AssistantEditViewModel
        {
            Id = a.Id,
            FullName = a.FullName,
            Phone = a.Phone,
            IsActive = a.IsActive,
            CanTakeAttendance = a.CanTakeAttendance,
            CanRecordPayments = a.CanRecordPayments,
            CanViewStudents = a.CanViewStudents,
            CanManageSchedule = a.CanManageSchedule,
            CanViewReports = a.CanViewReports
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AssistantEditViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _assistantService.UpdateAsync(new AssistantUpdateDto
        {
            Id = model.Id,
            FullName = model.FullName,
            Phone = model.Phone,
            IsActive = model.IsActive,
            CanTakeAttendance = model.CanTakeAttendance,
            CanRecordPayments = model.CanRecordPayments,
            CanViewStudents = model.CanViewStudents,
            CanManageSchedule = model.CanManageSchedule,
            CanViewReports = model.CanViewReports
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update assistant.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات وصلاحيات المساعد.";
        return RedirectToAction(nameof(Index));
    }
}
