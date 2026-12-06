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
// What exists: QuizzesController covering Quiz/Exam builder (Draft/Publish/Close,
//              BR-18 lock), timed student attempt runner with JSON autosave,
//              auto-submit at timeout, objective auto-grade, written manual grade
//              (BR-10, BR-16), answer review, and exam analytics (FR24-FR27).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class QuizzesController : Controller
{
    private readonly IQuizService _quizService;
    private readonly IQuestionBankService _questionBank;

    public QuizzesController(IQuizService quizService, IQuestionBankService questionBank)
    {
        _quizService = quizService;
        _questionBank = questionBank;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? groupId = null,
        QuizStatus? status = null,
        int page = 1,
        int pageSize = PagedResult<QuizListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        if (User.IsInRole(RoleNames.Assistant))
            return StatusCode(403);

        var results = await _quizService.GetPagedAsync(search, groupId, status, page, pageSize, ct);
        return View(new QuizzesIndexViewModel
        {
            Results = results,
            Search = search,
            GroupId = groupId,
            Status = status,
            GroupOptions = await _quizService.GetAccessibleGroupOptionsAsync(ct),
            CanManage = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Teacher),
            IsStudent = User.IsInRole(RoleNames.Student)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, int? topicId = null, CancellationToken ct = default)
    {
        var result = await _quizService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var quiz = result.Data!;
        var canManage = User.IsInRole(RoleNames.Admin) || User.IsInRole(RoleNames.Teacher);

        IReadOnlyList<QuestionListItemDto> bankQuestions = Array.Empty<QuestionListItemDto>();
        IReadOnlyList<LookupOptionDto> topics = Array.Empty<LookupOptionDto>();

        if (canManage && !quiz.IsStructureLocked)
        {
            var existingIds = quiz.Questions.Select(q => q.QuestionId).ToHashSet();
            bankQuestions = (await _questionBank.GetBankQuestionsForCourseAsync(quiz.CourseId, topicId, ct))
                .Where(q => !existingIds.Contains(q.Id))
                .ToList();
            topics = await _questionBank.GetTopicOptionsAsync(quiz.CourseId, ct);
        }

        return View(new QuizDetailsViewModel
        {
            Quiz = quiz,
            BankQuestions = bankQuestions,
            TopicOptions = topics,
            SelectedTopicId = topicId,
            CanManage = canManage,
            IsStudent = User.IsInRole(RoleNames.Student)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Create(int? groupId = null, CancellationToken ct = default)
    {
        var startCairo = CairoTimeHelper.ToCairo(DateTime.UtcNow);
        var endCairo = startCairo.AddDays(7);
        return View(new QuizFormViewModel
        {
            GroupId = groupId ?? 0,
            Type = QuizType.Quiz,
            DurationMinutes = 30,
            MaxAttempts = 1,
            StartAtCairo = new DateTime(startCairo.Year, startCairo.Month, startCairo.Day, startCairo.Hour, startCairo.Minute, 0),
            EndAtCairo = new DateTime(endCairo.Year, endCairo.Month, endCairo.Day, 23, 59, 0),
            GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(QuizFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _quizService.CreateAsync(new QuizFormDto
        {
            GroupId = model.GroupId,
            Title = model.Title,
            Type = model.Type,
            DurationMinutes = model.DurationMinutes,
            StartAtCairo = model.StartAtCairo,
            EndAtCairo = model.EndAtCairo,
            MaxAttempts = model.MaxAttempts,
            ShuffleQuestions = model.ShuffleQuestions,
            ShuffleOptions = model.ShuffleOptions
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create quiz.");
            model.GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم إنشاء الاختبار كمسودة. أضف الأسئلة ثم قم بنشره.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _quizService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var q = result.Data!;
        var startCairo = CairoTimeHelper.ToCairo(q.StartAtUtc);
        var endCairo = CairoTimeHelper.ToCairo(q.EndAtUtc);

        return View(new QuizFormViewModel
        {
            Id = q.Id,
            GroupId = q.GroupId,
            Title = q.Title,
            Type = q.Type,
            DurationMinutes = q.DurationMinutes,
            StartAtCairo = new DateTime(startCairo.Year, startCairo.Month, startCairo.Day, startCairo.Hour, startCairo.Minute, 0),
            EndAtCairo = new DateTime(endCairo.Year, endCairo.Month, endCairo.Day, endCairo.Hour, endCairo.Minute, 0),
            MaxAttempts = q.MaxAttempts,
            ShuffleQuestions = q.ShuffleQuestions,
            ShuffleOptions = q.ShuffleOptions,
            IsStructureLocked = q.IsStructureLocked,
            GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(QuizFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        var result = await _quizService.UpdateAsync(new QuizFormDto
        {
            Id = model.Id,
            GroupId = model.GroupId,
            Title = model.Title,
            Type = model.Type,
            DurationMinutes = model.DurationMinutes,
            StartAtCairo = model.StartAtCairo,
            EndAtCairo = model.EndAtCairo,
            MaxAttempts = model.MaxAttempts,
            ShuffleQuestions = model.ShuffleQuestions,
            ShuffleOptions = model.ShuffleOptions
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update quiz.");
            model.GroupOptions = await _quizService.GetManageableGroupOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث إعدادات الاختبار بنجاح.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddQuestion(int quizId, int questionId, decimal? pointsOverride = null, CancellationToken ct = default)
    {
        var result = await _quizService.AddQuestionAsync(new QuizQuestionAddDto
        {
            QuizId = quizId,
            QuestionId = questionId,
            PointsOverride = pointsOverride
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت إضافة السؤال إلى الاختبار."
            : (result.ErrorMessage ?? "تعذر إضافة السؤال.");

        return RedirectToAction(nameof(Details), new { id = quizId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuizQuestion(int quizId, int quizQuestionId, int order, decimal? pointsOverride = null, CancellationToken ct = default)
    {
        var result = await _quizService.UpdateQuizQuestionAsync(new QuizQuestionUpdateDto
        {
            QuizId = quizId,
            QuizQuestionId = quizQuestionId,
            Order = order,
            PointsOverride = pointsOverride
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم تحديث ترتيب/درجة السؤال."
            : (result.ErrorMessage ?? "تعذر تحديث السؤال.");

        return RedirectToAction(nameof(Details), new { id = quizId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveQuestion(int quizId, int quizQuestionId, CancellationToken ct = default)
    {
        var result = await _quizService.RemoveQuestionAsync(quizId, quizQuestionId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت إزالة السؤال من الاختبار."
            : (result.ErrorMessage ?? "تعذر إزالة السؤال.");

        return RedirectToAction(nameof(Details), new { id = quizId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id, CancellationToken ct = default)
    {
        var result = await _quizService.PublishAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم نشر الاختبار وإشعار طلاب المجموعة."
            : (result.ErrorMessage ?? "تعذر نشر الاختبار.");

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id, CancellationToken ct = default)
    {
        var result = await _quizService.CloseAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إغلاق الاختبار بنجاح."
            : (result.ErrorMessage ?? "تعذر إغلاق الاختبار.");

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(int id, CancellationToken ct = default)
    {
        var result = await _quizService.StartOrResumeAttemptAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage ?? "Unable to start quiz.";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (result.Data!.IsAlreadyCompleted)
        {
            TempData["Warning"] = "انتهى وقت المحاولة وتم تسليمها تلقائياً.";
            return RedirectToAction(nameof(Result), new { attemptId = result.Data.AttemptId });
        }

        return RedirectToAction(nameof(Take), new { attemptId = result.Data.AttemptId });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpGet]
    public async Task<IActionResult> Take(int attemptId, CancellationToken ct = default)
    {
        var result = await _quizService.GetAttemptTakeViewAsync(attemptId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var take = result.Data!;
        if (take.IsCompleted)
        {
            return RedirectToAction(nameof(Result), new { attemptId = take.AttemptId });
        }

        return View(take);
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Autosave([FromBody] AttemptAutosaveDto dto, CancellationToken ct = default)
    {
        var result = await _quizService.AutosaveAnswerAsync(dto, ct);
        if (!result.Succeeded)
        {
            return result.FailureKind switch
            {
                FailureKind.Forbidden => StatusCode(403, new { saved = false, message = result.ErrorMessage }),
                FailureKind.NotFound => NotFound(new { saved = false, message = result.ErrorMessage }),
                _ => BadRequest(new { saved = false, message = result.ErrorMessage })
            };
        }

        return Json(result.Data);
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(AttemptSubmitDto dto, CancellationToken ct = default)
    {
        var result = await _quizService.SubmitAttemptAsync(dto, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData[result.FailureKind == FailureKind.Conflict ? "Warning" : "Error"] =
                result.ErrorMessage ?? "تعذر تسليم الاختبار.";
            return RedirectToAction(nameof(Take), new { attemptId = dto.AttemptId });
        }

        TempData["Success"] = result.Data!.Status == AttemptStatus.AutoSubmitted
            ? "تم تسليم الاختبار تلقائياً بانتهاء الوقت."
            : "تم تسليم الاختبار بنجاح.";

        return RedirectToAction(nameof(Result), new { attemptId = dto.AttemptId });
    }

    [HttpGet]
    public async Task<IActionResult> Result(int attemptId, CancellationToken ct = default)
    {
        var result = await _quizService.GetAttemptResultAsync(attemptId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data);
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Grade(int attemptId, CancellationToken ct = default)
    {
        var result = await _quizService.GetAttemptForGradingAsync(attemptId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var attempt = result.Data!;
        var items = attempt.Answers
            .Where(a => a.Type == QuestionType.Written && a.AnswerId > 0)
            .Select(a => new WrittenAnswerGradeItemDto
            {
                AnswerId = a.AnswerId,
                AwardedPoints = a.AwardedPoints ?? 0m,
                Feedback = a.Feedback
            })
            .ToList();

        return View(new QuizGradeViewModel
        {
            Attempt = attempt,
            Items = items
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Grade(ManualQuizGradeDto dto, CancellationToken ct = default)
    {
        var result = await _quizService.GradeWrittenAnswersAsync(dto, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            TempData[result.FailureKind == FailureKind.Conflict ? "Warning" : "Error"] =
                result.ErrorMessage ?? "تعذر حفظ التصحيح.";
            return RedirectToAction(nameof(Grade), new { attemptId = dto.AttemptId });
        }

        TempData["Success"] = "تم حفظ تصحيح الإجابات المقالية وتحديث النتيجة.";
        return RedirectToAction(nameof(Result), new { attemptId = dto.AttemptId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Analytics(int id, CancellationToken ct = default)
    {
        var result = await _quizService.GetAnalyticsAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        return View(result.Data);
    }
}
