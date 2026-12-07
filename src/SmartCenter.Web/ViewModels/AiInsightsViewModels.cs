using System.ComponentModel.DataAnnotations;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: ViewModels for AI Insights dashboard (Risk Score + AiRequestLog),
//              AI Draft Question Generator & Review, and Student Study Plan.
// ═══════════════════════════════════════════════════════════════════════════

public class AiInsightsIndexViewModel
{
    public PagedResult<StudentRiskListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? GroupId { get; set; }
    public RiskLevel? Level { get; set; }
    public AiMode ConfiguredMode { get; set; } = AiMode.Local;
    public bool IsAdmin { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<AiRequestLogItemDto> RecentLogs { get; set; } = Array.Empty<AiRequestLogItemDto>();
}

public class GenerateQuestionsInputViewModel
{
    [Required]
    [Range(1, int.MaxValue)]
    public int TopicId { get; set; }

    [Range(1, 15)]
    public int Count { get; set; } = 5;

    [Required]
    [MinLength(30)]
    public string LectureText { get; set; } = string.Empty;

    public AiMode ConfiguredMode { get; set; } = AiMode.Local;
    public IReadOnlyList<LookupOptionDto> TopicOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public List<ReviewedDraftQuestionItemViewModel> Drafts { get; set; } = new();
}

public class ReviewedDraftQuestionItemViewModel
{
    public bool Selected { get; set; } = true;
    public int TopicId { get; set; }
    public QuestionType Type { get; set; } = QuestionType.MCQ;
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;
    public decimal Points { get; set; } = 1m;
    public string Text { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
    public int CorrectOptionIndex { get; set; }
}

public class LectureSummarizeRequestDto
{
    public int? LectureId { get; set; }
    public string? Text { get; set; }
}
