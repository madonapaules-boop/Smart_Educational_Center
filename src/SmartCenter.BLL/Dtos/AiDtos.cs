using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ AI Module DTOs (T3.3) ═══════════

public record StudentRiskMetricsInput(
    int AttendanceSessionsCount,
    int AbsentCount,
    int LateCount,
    IReadOnlyList<decimal> RecentGradesPercent,
    int PastDeadlineAssignmentsCount,
    int MissedAssignmentsCount,
    decimal TotalNetSubscriptionAmount,
    decimal TotalOverdueAmount);

public record TopicAccuracyInput(
    string TopicName,
    decimal AccuracyPercent,
    int AttemptsCount);

public record StudentRiskListItemDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    int? Score,
    RiskLevel? Level,
    IReadOnlyList<string> Reasons,
    AiMode Mode,
    DateTime? ComputedAtUtc);

public record AiRequestLogItemDto(
    int Id,
    AiRequestType Type,
    AiMode Mode,
    bool Success,
    int DurationMs,
    string? ErrorMessage,
    DateTime CreatedAt);

public class ReviewedAiQuestionSaveDto
{
    public int TopicId { get; set; }
    public QuestionType Type { get; set; } = QuestionType.MCQ;
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;
    public decimal Points { get; set; } = 1m;
    public string Text { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
    public int CorrectOptionIndex { get; set; }
}
