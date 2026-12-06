using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AcademicTermsController : Controller
{
    private readonly IAcademicTermService _termService;

    public AcademicTermsController(IAcademicTermService termService)
    {
        _termService = termService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<AcademicTermDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _termService.GetPagedAsync(search, page, pageSize, ct);
        return View(new AcademicTermsIndexViewModel { Results = results, Search = search });
    }

    [HttpGet]
    public IActionResult Create() => View(new AcademicTermFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AcademicTermFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _termService.CreateAsync(new AcademicTermFormDto
        {
            Name = model.Name,
            AcademicYear = model.AcademicYear,
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            IsCurrent = model.IsCurrent
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create academic term.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة الفصل الدراسي بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _termService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var dto = result.Data!;
        return View(new AcademicTermFormViewModel
        {
            Id = dto.Id,
            Name = dto.Name,
            AcademicYear = dto.AcademicYear,
            StartDate = dto.StartDate,
            EndDate = dto.EndDate,
            IsCurrent = dto.IsCurrent
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AcademicTermFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _termService.UpdateAsync(new AcademicTermFormDto
        {
            Id = model.Id,
            Name = model.Name,
            AcademicYear = model.AcademicYear,
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            IsCurrent = model.IsCurrent
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update term.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث الفصل الدراسي.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCurrent(int id, CancellationToken ct = default)
    {
        var result = await _termService.SetCurrentAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تعيين الفصل الدراسي الحالي."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }
}

[Authorize(Roles = RoleNames.Admin)]
public class CoursesController : Controller
{
    private readonly ICourseService _courseService;

    public CoursesController(ICourseService courseService)
    {
        _courseService = courseService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        string? gradeLevel = null,
        int page = 1,
        int pageSize = PagedResult<CourseDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _courseService.GetPagedAsync(search, gradeLevel, page, pageSize, ct);
        return View(new CoursesIndexViewModel { Results = results, Search = search, GradeLevel = gradeLevel });
    }

    [HttpGet]
    public IActionResult Create() => View(new CourseFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourseFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _courseService.CreateAsync(new CourseFormDto
        {
            Name = model.Name,
            Code = model.Code,
            Description = model.Description,
            GradeLevel = model.GradeLevel
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create course.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة الكورس بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _courseService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var dto = result.Data!;
        return View(new CourseFormViewModel
        {
            Id = dto.Id,
            Name = dto.Name,
            Code = dto.Code,
            Description = dto.Description,
            GradeLevel = dto.GradeLevel
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(CourseFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _courseService.UpdateAsync(new CourseFormDto
        {
            Id = model.Id,
            Name = model.Name,
            Code = model.Code,
            Description = model.Description,
            GradeLevel = model.GradeLevel
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update course.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث الكورس.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _courseService.DeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف الكورس."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }
}

[Authorize(Roles = RoleNames.Admin)]
public class RoomsController : Controller
{
    private readonly IRoomService _roomService;

    public RoomsController(IRoomService roomService)
    {
        _roomService = roomService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = PagedResult<RoomDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _roomService.GetPagedAsync(search, isActive, page, pageSize, ct);
        return View(new RoomsIndexViewModel { Results = results, Search = search, IsActive = isActive });
    }

    [HttpGet]
    public IActionResult Create() => View(new RoomFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoomFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _roomService.CreateAsync(new RoomFormDto
        {
            Name = model.Name,
            Capacity = model.Capacity,
            IsActive = model.IsActive
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create room.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة القاعة بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _roomService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var dto = result.Data!;
        return View(new RoomFormViewModel
        {
            Id = dto.Id,
            Name = dto.Name,
            Capacity = dto.Capacity,
            IsActive = dto.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(RoomFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _roomService.UpdateAsync(new RoomFormDto
        {
            Id = model.Id,
            Name = model.Name,
            Capacity = model.Capacity,
            IsActive = model.IsActive
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update room.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث القاعة.";
        return RedirectToAction(nameof(Index));
    }
}
