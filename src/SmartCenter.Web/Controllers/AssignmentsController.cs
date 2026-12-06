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
// What exists: AssignmentsController with group-scoped assignments, student
//              submissions (IsLate + validated uploads), teacher grading
//              (RowVersion + AuditLog + Notifications), and authorized private
//              submission downloads (BR-15).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class AssignmentsController : Controller
{
    private readonly IAssignmentService _assignmentService;
    private readonly IWebHostEnvironment _env;
    private readonly IOptions<UploadOptions> _uploadOptions;

    public AssignmentsController(
        IAssignmentService assignmentService,
        IWebHostEnvironment env,
        IOptions<UploadOptions> uploadOptions)
    {
        _assignmentService = assignmentService;
        _env = env;
        _uploadOptions = uploadOptions;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? groupId = null,
        int page = 1,
        int pageSize = PagedResult<AssignmentListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant))
            return StatusCode(403);

        var results = await _assignmentService.GetPagedAsync(search, groupId, page, pageSize, ct);
        return View(new AssignmentsIndexViewModel
        {
            Results = results,
            Search = search,
            GroupId = groupId,
            GroupOptions = await _assignmentService.GetAccessibleGroupOptionsAsync(ct),
            CanManage = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Teacher),
            IsStudent = User.IsInRole(RoleNames.Student)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _assignmentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        return View(new AssignmentDetailsViewModel
        {
            Assignment = d,
            SubmitForm = new AssignmentSubmitViewModel
            {
                AssignmentId = d.Id,
                TextAnswer = d.MySubmission?.TextAnswer
            },
            CanManage = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Teacher),
            IsStudent = User.IsInRole(RoleNames.Student)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Create(int? groupId = null, CancellationToken ct = default)
    {
        var defaultDueCairo = CairoTimeHelper.ToCairo(DateTime.UtcNow.AddDays(3));
        return View(new AssignmentFormViewModel
        {
            GroupId = groupId ?? 0,
            DueDateCairo = new DateTime(defaultDueCairo.Year, defaultDueCairo.Month, defaultDueCairo.Day, 23, 59, 0),
            GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssignmentFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _assignmentService.CreateAsync(new AssignmentFormDto
        {
            GroupId = model.GroupId,
            Title = model.Title,
            Description = model.Description,
            DueDateCairo = model.DueDateCairo,
            MaxScore = model.MaxScore,
            AllowResubmission = model.AllowResubmission
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create assignment.");
            model.GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم إنشاء الواجب وإشعار طلاب المجموعة.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _assignmentService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        var dueCairo = CairoTimeHelper.ToCairo(d.DueDateUtc);
        return View(new AssignmentFormViewModel
        {
            Id = d.Id,
            GroupId = d.GroupId,
            Title = d.Title,
            Description = d.Description,
            DueDateCairo = new DateTime(dueCairo.Year, dueCairo.Month, dueCairo.Day, dueCairo.Hour, dueCairo.Minute, 0),
            MaxScore = d.MaxScore,
            AllowResubmission = d.AllowResubmission,
            GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AssignmentFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _assignmentService.UpdateAsync(new AssignmentFormDto
        {
            Id = model.Id,
            GroupId = model.GroupId,
            Title = model.Title,
            Description = model.Description,
            DueDateCairo = model.DueDateCairo,
            MaxScore = model.MaxScore,
            AllowResubmission = model.AllowResubmission
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update assignment.");
            model.GroupOptions = await _assignmentService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث الواجب بنجاح.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(AssignmentSubmitViewModel model, CancellationToken ct = default)
    {
        string? filePath = null;
        if (model.File != null && model.File.Length > 0)
        {
            var upload = await UploadValidationHelper.SaveValidatedLearningFileAsync(
                model.File,
                ControllerResultHelper.ResolveWebRoot(_env),
                UploadCategories.Submissions,
                _uploadOptions.Value,
                ct);

            if (!upload.Ok)
            {
                TempData["Error"] = upload.Error ?? "Invalid submission file.";
                return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
            }

            filePath = upload.RelativePath;
        }

        var result = await _assignmentService.SubmitAsync(new AssignmentSubmitDto
        {
            AssignmentId = model.AssignmentId,
            TextAnswer = model.TextAnswer,
            FilePath = filePath
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to submit assignment.";
            return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
        }

        TempData["Success"] = "تم تسليم الواجب بنجاح.";
        return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Grade(int submissionId, CancellationToken ct = default)
    {
        var result = await _assignmentService.GetSubmissionForGradingAsync(submissionId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var s = result.Data!;
        return View(new AssignmentGradeViewModel
        {
            SubmissionId = s.Id,
            AssignmentId = s.AssignmentId,
            StudentName = s.StudentName,
            StudentCode = s.StudentCode,
            TextAnswer = s.TextAnswer,
            HasFile = !string.IsNullOrWhiteSpace(s.FilePath),
            SubmittedAtUtc = s.SubmittedAtUtc,
            IsLate = s.IsLate,
            MaxScore = s.MaxScore,
            Score = s.Score ?? 0m,
            Feedback = s.Feedback,
            RowVersionBase64 = s.RowVersionBase64
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Grade(AssignmentGradeViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _assignmentService.GradeSubmissionAsync(new AssignmentGradeDto
        {
            SubmissionId = model.SubmissionId,
            Score = model.Score,
            Feedback = model.Feedback,
            RowVersionBase64 = model.RowVersionBase64
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            if (result.FailureKind == FailureKind.Conflict)
            {
                TempData["Warning"] = result.ErrorMessage ?? "Concurrency conflict detected. Please reload and try again.";
                return RedirectToAction(nameof(Grade), new { submissionId = model.SubmissionId });
            }

            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to save grade.");
            return View(model);
        }

        TempData["Success"] = "تم حفظ الدرجة وإشعار الطالب وولي الأمر.";
        return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadSubmission(int submissionId, CancellationToken ct = default)
    {
        var result = await _assignmentService.GetSubmissionFileForDownloadAsync(submissionId, ct);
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
}
