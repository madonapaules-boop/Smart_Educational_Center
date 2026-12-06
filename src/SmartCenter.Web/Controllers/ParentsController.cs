using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize(Roles = $"{RoleNames.Admin},{RoleNames.Parent}")]
public class ParentsController : Controller
{
    private readonly IParentService _parentService;
    private readonly IStudentService _studentService;

    public ParentsController(IParentService parentService, IStudentService studentService)
    {
        _parentService = parentService;
        _studentService = studentService;
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<ParentListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _parentService.GetPagedAsync(search, page, pageSize, ct);
        return View(new ParentsIndexViewModel { Results = results, Search = search });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _parentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var students = User.IsInRole(RoleNames.Admin)
            ? await _studentService.GetActiveStudentOptionsAsync(ct)
            : Array.Empty<LookupOptionDto>();

        return View(new ParentDetailsViewModel
        {
            Parent = result.Data!,
            StudentOptions = students
        });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult Create() => View(new ParentCreateViewModel());

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ParentCreateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _parentService.CreateAsync(new ParentCreateDto
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            Address = model.Address,
            Password = model.Password
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create parent.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة ولي الأمر بنجاح.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _parentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var p = result.Data!;
        return View(new ParentEditViewModel
        {
            Id = p.Id,
            FullName = p.FullName,
            Phone = p.Phone,
            Address = p.Address
        });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ParentEditViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return View(model);

        var result = await _parentService.UpdateAsync(new ParentUpdateDto
        {
            Id = model.Id,
            FullName = model.FullName,
            Phone = model.Phone,
            Address = model.Address
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update parent.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات ولي الأمر.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkStudent(int parentId, int studentId, string relationship, CancellationToken ct = default)
    {
        var result = await _parentService.LinkStudentAsync(parentId, studentId, relationship, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم ربط الطالب بولي الأمر بنجاح."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Details), new { id = parentId });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlinkStudent(int parentId, int studentId, CancellationToken ct = default)
    {
        var result = await _parentService.UnlinkStudentAsync(parentId, studentId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم فك ارتباط الطالب بولي الأمر."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Details), new { id = parentId });
    }
}
