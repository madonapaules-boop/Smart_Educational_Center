using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: DONE
// What exists: QuestionsController managing Topics and the Question Bank
//              (MCQ, True/False, Written; Difficulty) with pagination and
//              Admin/Teacher isolation (BR-04, BR-07).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.AdminOrTeacher)]
public class QuestionsController : Controller
{
    private readonly IQuestionBankService _bank;

    public QuestionsController(IQuestionBankService bank)
    {
        _bank = bank;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? courseId = null,
        int? topicId = null,
        QuestionType? type = null,
        Difficulty? difficulty = null,
        int page = 1,
        int pageSize = PagedResult<QuestionListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var qResult = await _bank.GetQuestionsPagedAsync(search, courseId, topicId, type, difficulty, page, pageSize, ct);
        var mapped = ControllerResultHelper.MapFailure(this, qResult);
        if (mapped != null) return mapped;

        var topicsRes = await _bank.GetTopicsAsync(courseId, ct);
        var courses = await _bank.GetCourseOptionsAsync(ct);

        return View(new QuestionsIndexViewModel
        {
            Results = qResult.Data!,
            Topics = topicsRes.Data ?? Array.Empty<TopicDto>(),
            Search = search,
            CourseId = courseId,
            TopicId = topicId,
            Type = type,
            Difficulty = difficulty,
            CourseOptions = courses,
            TopicOptions = await _bank.GetTopicOptionsAsync(courseId, ct),
            NewTopic = new TopicFormViewModel { CourseId = courseId ?? (courses.FirstOrDefault()?.Id ?? 0) }
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTopic(TopicFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "يرجى اختيار الكورس وإدخال اسم الموضوع.";
            return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
        }

        var result = await _bank.CreateTopicAsync(new TopicFormDto
        {
            CourseId = model.CourseId,
            Name = model.Name
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت إضافة الموضوع إلى بنك الأسئلة."
            : (result.ErrorMessage ?? "تعذر إضافة الموضوع.");

        return RedirectToAction(nameof(Index), new { courseId = model.CourseId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteTopic(int topicId, int? courseId = null, CancellationToken ct = default)
    {
        var result = await _bank.DeleteTopicAsync(topicId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف الموضوع بنجاح."
            : (result.ErrorMessage ?? "تعذر حذف الموضوع.");

        return RedirectToAction(nameof(Index), new { courseId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTopicJson([FromBody] TopicFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid || model.CourseId <= 0 || string.IsNullOrWhiteSpace(model.Name))
        {
            return BadRequest(new { message = "يرجى اختيار الكورس وإدخال اسم الموضوع." });
        }

        var result = await _bank.CreateTopicAsync(new TopicFormDto
        {
            CourseId = model.CourseId,
            Name = model.Name
        }, ct);

        if (!result.Succeeded)
        {
            return result.FailureKind switch
            {
                FailureKind.Forbidden => StatusCode(403, new { message = result.ErrorMessage ?? "غير مصرح." }),
                FailureKind.NotFound => NotFound(new { message = result.ErrorMessage ?? "الكورس غير موجود." }),
                _ => BadRequest(new { message = result.ErrorMessage ?? "تعذر إضافة الموضوع." })
            };
        }

        var courses = await _bank.GetCourseOptionsAsync(ct);
        var courseName = courses.FirstOrDefault(c => c.Id == model.CourseId)?.Label;
        var label = string.IsNullOrWhiteSpace(courseName) ? model.Name.Trim() : $"{courseName} — {model.Name.Trim()}";
        return Json(new { id = result.Data, label });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? topicId = null, CancellationToken ct = default)
    {
        var topics = await _bank.GetTopicOptionsAsync(null, ct);
        var courses = await _bank.GetCourseOptionsAsync(ct);
        return View(new QuestionFormViewModel
        {
            TopicId = topicId ?? (topics.FirstOrDefault()?.Id ?? 0),
            Type = QuestionType.MCQ,
            Difficulty = Difficulty.Medium,
            Points = 1m,
            CorrectOptionIndex = 0,
            Options = BuildDefaultOptions(4),
            TopicOptions = topics,
            CourseOptions = courses
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(QuestionFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.TopicOptions = await _bank.GetTopicOptionsAsync(null, ct);
            model.CourseOptions = await _bank.GetCourseOptionsAsync(ct);
            if (model.Options.Count < 4) model.Options.AddRange(BuildDefaultOptions(4 - model.Options.Count, model.Options.Count));
            return View(model);
        }

        var dto = ToQuestionDto(model);
        var result = await _bank.CreateQuestionAsync(dto, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create question.");
            model.TopicOptions = await _bank.GetTopicOptionsAsync(null, ct);
            model.CourseOptions = await _bank.GetCourseOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تمت إضافة السؤال إلى بنك الأسئلة.";
        return RedirectToAction(nameof(Index), new { topicId = model.TopicId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _bank.GetQuestionByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var q = result.Data!;
        var options = q.Options
            .Select(o => new QuestionOptionInputViewModel { Id = o.Id, Text = o.Text, Order = o.Order })
            .ToList();

        var correctIdx = q.Options
            .Select((o, idx) => new { o.IsCorrect, idx })
            .FirstOrDefault(x => x.IsCorrect)?.idx ?? 0;

        while (options.Count < 4)
        {
            options.Add(new QuestionOptionInputViewModel { Order = options.Count + 1 });
        }

        return View(new QuestionFormViewModel
        {
            Id = q.Id,
            TopicId = q.TopicId,
            Type = q.Type,
            Text = q.Text,
            Difficulty = q.Difficulty,
            Points = q.Points,
            CorrectOptionIndex = correctIdx,
            Options = options,
            TopicOptions = await _bank.GetTopicOptionsAsync(null, ct),
            CourseOptions = await _bank.GetCourseOptionsAsync(ct)
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(QuestionFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.TopicOptions = await _bank.GetTopicOptionsAsync(null, ct);
            model.CourseOptions = await _bank.GetCourseOptionsAsync(ct);
            return View(model);
        }

        var result = await _bank.UpdateQuestionAsync(ToQuestionDto(model), ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update question.");
            model.TopicOptions = await _bank.GetTopicOptionsAsync(null, ct);
            model.CourseOptions = await _bank.GetCourseOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث السؤال بنجاح.";
        return RedirectToAction(nameof(Index), new { topicId = model.TopicId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _bank.SoftDeleteQuestionAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف السؤال من بنك الأسئلة (مع الحفاظ على السجلات التاريخية)."
            : (result.ErrorMessage ?? "تعذر حذف السؤال.");

        return RedirectToAction(nameof(Index));
    }

    private static List<QuestionOptionInputViewModel> BuildDefaultOptions(int count, int offset = 0) =>
        Enumerable.Range(1, Math.Max(0, count))
            .Select(i => new QuestionOptionInputViewModel { Order = offset + i })
            .ToList();

    private static QuestionFormDto ToQuestionDto(QuestionFormViewModel model)
    {
        var options = new List<QuestionOptionFormDto>();

        if (model.Type == QuestionType.TrueFalse)
        {
            var tf = model.Options.Where(o => !string.IsNullOrWhiteSpace(o.Text)).Take(2).ToList();
            if (tf.Count == 2)
            {
                for (var i = 0; i < 2; i++)
                {
                    options.Add(new QuestionOptionFormDto
                    {
                        Id = tf[i].Id,
                        Text = tf[i].Text,
                        IsCorrect = model.CorrectOptionIndex == i,
                        Order = i + 1
                    });
                }
            }
            else
            {
                options.Add(new QuestionOptionFormDto { Text = "صح / True", IsCorrect = model.CorrectOptionIndex == 0, Order = 1 });
                options.Add(new QuestionOptionFormDto { Text = "خطأ / False", IsCorrect = model.CorrectOptionIndex == 1, Order = 2 });
            }
        }
        else if (model.Type == QuestionType.MCQ)
        {
            for (var i = 0; i < model.Options.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(model.Options[i].Text)) continue;
                options.Add(new QuestionOptionFormDto
                {
                    Id = model.Options[i].Id,
                    Text = model.Options[i].Text,
                    IsCorrect = model.CorrectOptionIndex == i,
                    Order = i + 1
                });
            }
        }

        return new QuestionFormDto
        {
            Id = model.Id,
            TopicId = model.TopicId,
            Type = model.Type,
            Text = model.Text,
            Difficulty = model.Difficulty,
            Points = model.Points,
            Options = options
        };
    }
}
