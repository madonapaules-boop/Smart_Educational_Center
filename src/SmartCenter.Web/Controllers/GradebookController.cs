using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: DONE
// What exists: GradebookController providing unified Group and Student
//              gradebooks (assignments + quizzes + manual grades) with
//              Admin/Teacher/Student/Parent isolation (BR-04, BR-07) and
//              RowVersion + AuditLog manual grade management (BR-10, BR-16).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class GradebookController : Controller
{
    private readonly IGradebookService _gradebook;

    public GradebookController(IGradebookService gradebook)
    {
        _gradebook = gradebook;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? groupId = null, CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant))
            return StatusCode(403);

        if (User.IsInRole(RoleNames.Student) || User.IsInRole(RoleNames.Parent))
            return RedirectToAction(nameof(Student));

        var groupOptions = await _gradebook.GetManageableGroupOptionsAsync(ct);
        var selectedGroupId = groupId ?? groupOptions.FirstOrDefault()?.Id;

        GroupGradebookDto? board = null;
        IReadOnlyList<LookupOptionDto> studentOptions = Array.Empty<LookupOptionDto>();

        if (selectedGroupId.HasValue)
        {
            var res = await _gradebook.GetGroupGradebookAsync(selectedGroupId.Value, ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            if (mapped != null) return mapped;

            board = res.Data;
            studentOptions = await _gradebook.GetGroupStudentOptionsAsync(selectedGroupId.Value, ct);
        }

        return View(new GroupGradebookViewModel
        {
            GroupId = selectedGroupId,
            GroupOptions = groupOptions,
            StudentOptions = studentOptions,
            Gradebook = board,
            NewManualGrade = new ManualGradeFormViewModel
            {
                GroupId = selectedGroupId ?? 0,
                MaxScore = 100m
            }
        });
    }

    [HttpGet]
    public async Task<IActionResult> Student(int? studentId = null, CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant))
            return StatusCode(403);

        var studentOptions = await _gradebook.GetAccessibleStudentOptionsAsync(ct);
        var canChoose = !User.IsInRole(RoleNames.Student) && studentOptions.Count > 0;

        if (!studentId.HasValue && User.IsInRole(RoleNames.Admin) || (!studentId.HasValue && User.IsInRole(RoleNames.Teacher)))
        {
            studentId = studentOptions.FirstOrDefault()?.Id;
        }

        StudentGradebookDto? data = null;
        if (studentId.HasValue || User.IsInRole(RoleNames.Student) || User.IsInRole(RoleNames.Parent))
        {
            var res = await _gradebook.GetStudentGradebookAsync(studentId, ct);
            var mapped = ControllerResultHelper.MapFailure(this, res);
            if (mapped != null && res.FailureKind != FailureKind.NotFound) return mapped;

            if (res.Succeeded)
            {
                data = res.Data;
                studentId = data!.StudentId;
            }
            else if (!string.IsNullOrWhiteSpace(res.ErrorMessage))
            {
                TempData["Info"] = res.ErrorMessage;
            }
        }

        return View(new StudentGradebookViewModel
        {
            StudentId = studentId,
            StudentOptions = studentOptions,
            Gradebook = data,
            CanChooseStudent = canChoose
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateManual(ManualGradeFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "يرجى استكمال بيانات الدرجة اليدوية بشكل صحيح.";
            return RedirectToAction(nameof(Index), new { groupId = model.GroupId });
        }

        var result = await _gradebook.CreateManualGradeAsync(new ManualGradeFormDto
        {
            GroupId = model.GroupId,
            StudentId = model.StudentId,
            Title = model.Title,
            Score = model.Score,
            MaxScore = model.MaxScore,
            Notes = model.Notes
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تسجيل الدرجة اليدوية في سجل الدرجات."
            : (result.ErrorMessage ?? "تعذر تسجيل الدرجة.");

        return RedirectToAction(nameof(Index), new { groupId = model.GroupId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> EditManual(int id, CancellationToken ct = default)
    {
        var result = await _gradebook.GetManualGradeForEditAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        return View(new ManualGradeFormViewModel
        {
            Id = d.Id,
            GroupId = d.GroupId,
            StudentId = d.StudentId,
            Title = d.Title,
            Score = d.Score,
            MaxScore = d.MaxScore,
            Notes = d.Notes,
            RowVersionBase64 = d.RowVersionBase64,
            StudentOptions = await _gradebook.GetGroupStudentOptionsAsync(d.GroupId, ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditManual(ManualGradeFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.StudentOptions = await _gradebook.GetGroupStudentOptionsAsync(model.GroupId, ct);
            return View(model);
        }

        var result = await _gradebook.UpdateManualGradeAsync(new ManualGradeFormDto
        {
            Id = model.Id,
            GroupId = model.GroupId,
            StudentId = model.StudentId,
            Title = model.Title,
            Score = model.Score,
            MaxScore = model.MaxScore,
            Notes = model.Notes,
            RowVersionBase64 = model.RowVersionBase64
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update grade.");
            model.StudentOptions = await _gradebook.GetGroupStudentOptionsAsync(model.GroupId, ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث الدرجة اليدوية وحفظها في سجل المراجعة.";
        return RedirectToAction(nameof(Index), new { groupId = model.GroupId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteManual(int id, int groupId, CancellationToken ct = default)
    {
        var result = await _gradebook.DeleteManualGradeAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف الدرجة اليدوية بنجاح."
            : (result.ErrorMessage ?? "تعذر حذف الدرجة.");

        return RedirectToAction(nameof(Index), new { groupId });
    }
}
