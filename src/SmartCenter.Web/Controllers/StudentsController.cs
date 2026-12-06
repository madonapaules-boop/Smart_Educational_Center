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

[Authorize]
public class StudentsController : Controller
{
    private readonly IStudentService _studentService;
    private readonly IOwnershipService _ownership;
    private readonly IWebHostEnvironment _env;
    private readonly IOptions<UploadOptions> _uploadOptions;

    public StudentsController(
        IStudentService studentService,
        IOwnershipService ownership,
        IWebHostEnvironment env,
        IOptions<UploadOptions> uploadOptions)
    {
        _studentService = studentService;
        _ownership = ownership;
        _env = env;
        _uploadOptions = uploadOptions;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        string? gradeLevel = null,
        bool includeDeleted = false,
        int page = 1,
        int pageSize = PagedResult<StudentListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant) && !await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanViewStudents, ct))
        {
            return StatusCode(403);
        }

        var results = await _studentService.GetPagedAsync(search, gradeLevel, includeDeleted, page, pageSize, ct);
        return View(new StudentsIndexViewModel
        {
            Results = results,
            Search = search,
            GradeLevel = gradeLevel,
            IncludeDeleted = includeDeleted
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _studentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult Create() => View(new StudentCreateViewModel());

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudentCreateViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        string? photoPath = null;
        if (model.PhotoFile != null && model.PhotoFile.Length > 0)
        {
            var upload = await UploadValidationHelper.SaveValidatedFileAsync(
                model.PhotoFile,
                ControllerResultHelper.ResolveWebRoot(_env),
                UploadCategories.Photos,
                _uploadOptions.Value,
                imageOnly: true,
                ct);

            if (!upload.Ok)
            {
                ModelState.AddModelError(nameof(model.PhotoFile), upload.Error ?? "Invalid photo file.");
                return View(model);
            }
            photoPath = upload.RelativePath;
        }

        var result = await _studentService.CreateAsync(new StudentCreateDto
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            GradeLevel = model.GradeLevel,
            StudentCode = model.StudentCode,
            Password = model.Password,
            PhotoPath = photoPath
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create student.");
            return View(model);
        }

        TempData["Success"] = "تمت إضافة الطالب بنجاح.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _studentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var s = result.Data!;
        return View(new StudentEditViewModel
        {
            Id = s.Id,
            FullName = s.FullName,
            Phone = s.Phone,
            GradeLevel = s.GradeLevel,
            StudentCode = s.StudentCode,
            ExistingPhotoPath = s.PhotoPath
        });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(StudentEditViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        string? photoPath = null;
        if (model.PhotoFile != null && model.PhotoFile.Length > 0)
        {
            var upload = await UploadValidationHelper.SaveValidatedFileAsync(
                model.PhotoFile,
                ControllerResultHelper.ResolveWebRoot(_env),
                UploadCategories.Photos,
                _uploadOptions.Value,
                imageOnly: true,
                ct);

            if (!upload.Ok)
            {
                ModelState.AddModelError(nameof(model.PhotoFile), upload.Error ?? "Invalid photo file.");
                return View(model);
            }
            photoPath = upload.RelativePath;
        }

        var result = await _studentService.UpdateAsync(new StudentUpdateDto
        {
            Id = model.Id,
            FullName = model.FullName,
            Phone = model.Phone,
            GradeLevel = model.GradeLevel,
            StudentCode = model.StudentCode,
            PhotoPath = photoPath
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update student.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات الطالب.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SoftDelete(int id, CancellationToken ct = default)
    {
        var result = await _studentService.SoftDeleteAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف الطالب مؤقتاً."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id, CancellationToken ct = default)
    {
        var result = await _studentService.RestoreAsync(id, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت استعادة ملف الطالب."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Index), new { includeDeleted = true });
    }

    [HttpGet]
    public async Task<IActionResult> QrCard(int id, CancellationToken ct = default)
    {
        var result = await _studentService.GetQrCardAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data);
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpGet]
    public async Task<IActionResult> MyQrCard(CancellationToken ct = default)
    {
        var result = await _studentService.GetMyQrCardAsync(ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View("QrCard", result.Data);
    }

    [HttpGet]
    public async Task<IActionResult> QrImage(int id, CancellationToken ct = default)
    {
        var result = await _studentService.GetQrCardAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var bytes = _studentService.GenerateQrCodePng(result.Data!.QrToken);
        return File(bytes, "image/png", $"qr-{result.Data.StudentCode}.png");
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult Import() => View(new StudentImportViewModel());

    [Authorize(Roles = RoleNames.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(StudentImportViewModel model, CancellationToken ct = default)
    {
        if (model.ExcelFile == null || model.ExcelFile.Length == 0)
        {
            ModelState.AddModelError(nameof(model.ExcelFile), "Please select an .xlsx file.");
            return View(model);
        }

        if (model.ExcelFile.Length > _uploadOptions.Value.MaxFileSizeBytes)
        {
            ModelState.AddModelError(nameof(model.ExcelFile), "File exceeds the maximum allowed size.");
            return View(model);
        }

        var ext = Path.GetExtension(model.ExcelFile.FileName);
        if (!string.Equals(ext, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.ExcelFile), "Only .xlsx Excel files are supported.");
            return View(model);
        }

        await using var stream = model.ExcelFile.OpenReadStream();
        var result = await _studentService.ImportFromExcelAsync(stream, ct);
        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Import failed.");
            return View(model);
        }

        model.Result = result.Data;
        TempData["Success"] = $"تم استيراد {result.Data!.ImportedCount} طالب (تم تخطي {result.Data.SkippedCount}).";
        return View(model);
    }

    [Authorize(Roles = RoleNames.Admin)]
    [HttpGet]
    public IActionResult DownloadImportTemplate()
    {
        var bytes = _studentService.GenerateImportTemplateExcel();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "students-import-template.xlsx");
    }
}
