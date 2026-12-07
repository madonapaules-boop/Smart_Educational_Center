using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: AiInsightsController serving Risk Insights (Admin/Teacher),
//              batch risk refresh, AI Draft Question Generator + Teacher Review,
//              JSON Lecture Summarizer endpoint, and Student Study Plan (FR44-FR48).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize]
public class AiInsightsController : Controller
{
    private readonly IAiInsightsService _insights;
    private readonly IAiService _aiService;
    private readonly ICurrentUserService _currentUser;
    private readonly ILectureService _lectureService;
    private readonly IOptions<AiOptions> _aiOptions;

    public AiInsightsController(
        IAiInsightsService insights,
        IAiService aiService,
        ICurrentUserService currentUser,
        ILectureService lectureService,
        IOptions<AiOptions> aiOptions)
    {
        _insights = insights;
        _aiService = aiService;
        _currentUser = currentUser;
        _lectureService = lectureService;
        _aiOptions = aiOptions;
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? groupId = null,
        RiskLevel? level = null,
        int page = 1,
        int pageSize = PagedResult<StudentRiskListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var result = await _insights.GetRiskInsightsPagedAsync(search, groupId, level, page, pageSize, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var isAdmin = User.IsInRole(RoleNames.Admin);
        return View(new AiInsightsIndexViewModel
        {
            Results = result.Data!,
            Search = search,
            GroupId = groupId,
            Level = level,
            ConfiguredMode = _aiOptions.Value.Mode,
            IsAdmin = isAdmin,
            GroupOptions = await _insights.GetAccessibleGroupOptionsAsync(ct),
            RecentLogs = isAdmin ? await _insights.GetRecentLogsAsync(20, ct) : Array.Empty<AiRequestLogItemDto>()
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RefreshAll(int? groupId = null, CancellationToken ct = default)
    {
        var result = await _insights.RefreshRiskScoresAsync(groupId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"تم تحديث مؤشر الخطر لـ {result.Data} طالب. / Refreshed risk scores for {result.Data} student(s)."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index), new { groupId });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpGet]
    public async Task<IActionResult> GenerateQuestions(int? topicId = null, CancellationToken ct = default)
    {
        return View(new GenerateQuestionsInputViewModel
        {
            TopicId = topicId ?? 0,
            Count = 5,
            ConfiguredMode = _aiOptions.Value.Mode,
            TopicOptions = await _insights.GetTopicOptionsAsync(ct)
        });
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateQuestions(GenerateQuestionsInputViewModel model, CancellationToken ct = default)
    {
        model.ConfiguredMode = _aiOptions.Value.Mode;
        model.TopicOptions = await _insights.GetTopicOptionsAsync(ct);

        if (!ModelState.IsValid)
            return View(model);

        var drafts = await _aiService.GenerateQuestionsAsync(model.LectureText, model.Count, model.TopicId, ct);
        model.Drafts = drafts.Select(d => new ReviewedDraftQuestionItemViewModel
        {
            Selected = true,
            TopicId = d.TopicId,
            Type = d.Type,
            Difficulty = d.Difficulty,
            Points = 1m,
            Text = d.Text,
            Options = d.Options.ToList(),
            CorrectOptionIndex = d.CorrectOptionIndex
        }).ToList();

        if (model.Drafts.Count == 0)
        {
            TempData["Warning"] = "لم يتم استخراج أسئلة كافية؛ أدخل نص محاضرة أطول. / Not enough content to generate draft questions.";
        }

        return View(model);
    }

    [Authorize(Roles = RoleNames.AdminOrTeacher)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveGeneratedQuestions(GenerateQuestionsInputViewModel model, CancellationToken ct = default)
    {
        var selected = model.Drafts
            .Where(d => d.Selected && !string.IsNullOrWhiteSpace(d.Text))
            .Select(d => new ReviewedAiQuestionSaveDto
            {
                TopicId = d.TopicId > 0 ? d.TopicId : model.TopicId,
                Type = d.Type,
                Difficulty = d.Difficulty,
                Points = d.Points,
                Text = d.Text,
                Options = d.Options,
                CorrectOptionIndex = d.CorrectOptionIndex
            })
            .ToList();

        var result = await _insights.SaveReviewedQuestionsAsync(selected, ct);
        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;

            TempData["Error"] = result.ErrorMessage ?? "Unable to save generated questions.";
            model.ConfiguredMode = _aiOptions.Value.Mode;
            model.TopicOptions = await _insights.GetTopicOptionsAsync(ct);
            return View(nameof(GenerateQuestions), model);
        }

        TempData["Success"] = $"تم حفظ {result.Data} سؤال في بنك الأسئلة. / Saved {result.Data} reviewed question(s) to Question Bank.";
        return RedirectToAction("Index", "Questions", new { topicId = model.TopicId > 0 ? (int?)model.TopicId : null });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SummarizeLecture([FromBody] LectureSummarizeRequestDto request, CancellationToken ct = default)
    {
        var text = request.Text?.Trim();

        if (request.LectureId.HasValue && request.LectureId.Value > 0)
        {
            var lecResult = await _lectureService.GetByIdAsync(request.LectureId.Value, ct);
            if (!lecResult.Succeeded)
            {
                return lecResult.FailureKind == FailureKind.Forbidden ? StatusCode(403) : NotFound();
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                var d = lecResult.Data!;
                text = !string.IsNullOrWhiteSpace(d.TextContent) ? d.TextContent : d.Description ?? d.Title;
            }
        }

        if (string.IsNullOrWhiteSpace(text))
            return BadRequest(new { error = "No lecture text available to summarize." });

        var summary = await _aiService.SummarizeLectureAsync(text, ct);
        return Json(new
        {
            summary = summary.Summary,
            keyTerms = summary.KeyTerms,
            mode = summary.Mode.ToString()
        });
    }

    [Authorize(Roles = RoleNames.Student)]
    [HttpGet]
    public async Task<IActionResult> StudyPlan(CancellationToken ct = default)
    {
        if (!_currentUser.StudentId.HasValue)
            return StatusCode(403);

        var plan = await _aiService.BuildStudyPlanAsync(_currentUser.StudentId.Value, ct);
        return View(plan);
    }
}
