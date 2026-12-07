using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: Provider abstractions (ILocalAiProvider, IAdvancedAiProvider)
//              and IAiInsightsService for Admin/Teacher risk insights,
//              draft question saving after review, and request logs.
// ═══════════════════════════════════════════════════════════════════════════

public interface ILocalAiProvider
{
    RiskScoreResultDto ComputeRisk(int studentId, StudentRiskMetricsInput metrics, DateTime utcNow);
    LectureSummaryDto SummarizeLecture(string text);
    IReadOnlyList<DraftQuestionDto> GenerateQuestions(string text, int count, int topicId);
    StudyPlanDto BuildStudyPlan(int studentId, IReadOnlyList<TopicAccuracyInput> topics);
}

public interface IAdvancedAiProvider
{
    Task<RiskScoreResultDto> ComputeRiskAsync(int studentId, StudentRiskMetricsInput metrics, DateTime utcNow, CancellationToken ct = default);
    Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default);
    Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(string text, int count, int topicId, CancellationToken ct = default);
    Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, IReadOnlyList<TopicAccuracyInput> topics, CancellationToken ct = default);
}

public interface IAiInsightsService
{
    Task<ServiceResult<PagedResult<StudentRiskListItemDto>>> GetRiskInsightsPagedAsync(
        string? search,
        int? groupId,
        RiskLevel? level,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<int>> RefreshRiskScoresAsync(int? groupId = null, CancellationToken ct = default);
    Task<IReadOnlyList<AiRequestLogItemDto>> GetRecentLogsAsync(int take = 20, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetTopicOptionsAsync(CancellationToken ct = default);
    Task<ServiceResult<int>> SaveReviewedQuestionsAsync(IReadOnlyList<ReviewedAiQuestionSaveDto> questions, CancellationToken ct = default);
}
