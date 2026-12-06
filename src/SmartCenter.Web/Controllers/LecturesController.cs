using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.3 | Owner: Attendance, Content & Assignments | Status: DONE
// What exists: LecturesController with group-scoped list/details/download
//              (BR-04, BR-15) and teacher/admin create/edit/delete.
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class LecturesController : Controller
{
    private readonly ILectureService _lectureService;
    private readonly IWebHostEnvironment _env;
    private readonly IOptions<UploadOptions> _uploadOptions;

    public LecturesController(
        ILectureService lectureService,
        IWebHostEnvironment env,
        IOptions<UploadOptions> uploadOptions)
    {
        _lectureService = lectureService;
        _env = env;
        _uploadOptions = uploadOptions;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? groupId = null,
        int page = 1,
        int pageSize = PagedResult<LectureListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant))
            return StatusCode(403);

        var results = await _lectureService.GetPagedAsync(search, groupId, page, pageSize, ct);
        return View(new LecturesIndexViewModel
        {
            Results = results,
            Search = search,
            GroupId = groupId,
            GroupOptions = await _lectureService.GetAccessibleGroupOptionsAsync(ct),
            CanManage = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Teacher)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _lectureService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data!);
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id, CancellationToken ct = default)
    {
        var result = await _lectureService.GetFileForDownloadAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded || result.Data == null)
            return NotFound();

        var resolved = UploadValidationHelper.ResolveSafeUploadFile(
            ControllerResultHelper.ResolveWebRoot(_env),
            result.Data.RelativePath);

        if (!resolved.Exists)
            return NotFound();

        return PhysicalFile(resolved.PhysicalPath, resolved.ContentType, result.Data.DownloadFileName);
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Create(int? groupId = null, CancellationToken ct = default)
    {
        return View(new LectureFormViewModel
        {
            GroupId = groupId ?? 0,
            GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LectureFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        string? filePath = null;
        if (model.File != null && model.File.Length > 0)
        {
            var upload = await UploadValidationHelper.SaveValidatedLearningFileAsync(
                model.File,
                ControllerResultHelper.ResolveWebRoot(_env),
                UploadCategories.Lectures,
                _uploadOptions.Value,
                ct);

            if (!upload.Ok)
            {
                ModelState.AddModelError(nameof(model.File), upload.Error ?? "Invalid file upload.");
                model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
                return View(model);
            }

            filePath = upload.RelativePath;
        }

        var result = await _lectureService.CreateAsync(new LectureFormDto
        {
            GroupId = model.GroupId,
            Title = model.Title,
            Description = model.Description,
            VideoUrl = model.VideoUrl,
            TextContent = model.TextContent,
            FilePath = filePath
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to save lecture.");
            model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تمت إضافة المحاضرة وإشعار طلاب المجموعة.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _lectureService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        return View(new LectureFormViewModel
        {
            Id = d.Id,
            GroupId = d.GroupId,
            Title = d.Title,
            Description = d.Description,
            VideoUrl = d.VideoUrl,
            TextContent = d.TextContent,
            ExistingFilePath = d.FilePath,
            GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(LectureFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        string? filePath = null;
        if (model.File != null && model.File.Length > 0)
        {
            var upload = await UploadValidationHelper.SaveValidatedLearningFileAsync(
                model.File,
                ControllerResultHelper.ResolveWebRoot(_env),
                UploadCategories.Lectures,
                _uploadOptions.Value,
                ct);

            if (!upload.Ok)
            {
                ModelState.AddModelError(nameof(model.File), upload.Error ?? "Invalid file upload.");
                model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
                return View(model);
            }

            filePath = upload.RelativePath;
        }

        var result = await _lectureService.UpdateAsync(new LectureFormDto
        {
            Id = model.Id,
            GroupId = model.GroupId,
            Title = model.Title,
            Description = model.Description,
            VideoUrl = model.VideoUrl,
            TextContent = model.TextContent,
            FilePath = filePath,
            RemoveExistingFile = model.RemoveExistingFile
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update lecture.");
            model.GroupOptions = await _lectureService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث المحاضرة بنجاح.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _lectureService.DeleteAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData["Success"] = "تم حذف المحاضرة.";
        return RedirectToAction(nameof(Index));
    }
}
