using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Dtos;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: IN-PROGRESS
// What exists: DTOs for Topics & Question Bank, Quiz/Exam Builder, Timed
//              Quiz Attempts + Autosave + Auto-Grading + Manual Grading,
//              Exam Analytics, and Unified Gradebook (Group & Student).
// ═══════════════════════════════════════════════════════════════════════════

public record TopicDto(
    int Id,
    int CourseId,
    string CourseName,
    string Name,
    int QuestionCount);

public class TopicFormDto
{
    public int Id { get; set; }
    public int CourseId { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class QuestionOptionFormDto
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int Order { get; set; }
}

public record QuestionOptionDto(
    int Id,
    string Text,
    bool IsCorrect,
    int Order);

public record QuestionListItemDto(
    int Id,
    int TopicId,
    string TopicName,
    int CourseId,
    string CourseName,
    QuestionType Type,
    Difficulty Difficulty,
    string Text,
    decimal Points,
    bool IsAiGenerated,
    int CreatedByTeacherId,
    string CreatedByTeacherName,
    int OptionCount);

public class QuestionDetailDto
{
    public int Id { get; set; }
    public int TopicId { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public QuestionType Type { get; set; }
    public string Text { get; set; } = string.Empty;
    public Difficulty Difficulty { get; set; }
    public decimal Points { get; set; }
    public int CreatedByTeacherId { get; set; }
    public bool IsAiGenerated { get; set; }
    public IReadOnlyList<QuestionOptionDto> Options { get; set; } = Array.Empty<QuestionOptionDto>();
}

public class QuestionFormDto
{
    public int Id { get; set; }
    public int TopicId { get; set; }
    public QuestionType Type { get; set; } = QuestionType.MCQ;
    public string Text { get; set; } = string.Empty;
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;
    public decimal Points { get; set; } = 1m;
    public bool IsAiGenerated { get; set; }
    public List<QuestionOptionFormDto> Options { get; set; } = new();
}

public record QuizListItemDto(
    int Id,
    int GroupId,
    string GroupName,
    string CourseName,
    string Title,
    QuizType Type,
    int DurationMinutes,
    decimal TotalPoints,
    DateTime StartAtUtc,
    DateTime EndAtUtc,
    int MaxAttempts,
    QuizStatus Status,
    int QuestionCount,
    int AttemptCount,
    int MyAttemptsUsed,
    int? MyInProgressAttemptId,
    int? MyLatestAttemptId,
    AttemptStatus? MyLatestAttemptStatus,
    decimal? MyBestScore);

public record QuizQuestionItemDto(
    int QuizQuestionId,
    int QuestionId,
    int Order,
    decimal DefaultPoints,
    decimal? PointsOverride,
    decimal EffectivePoints,
    QuestionType Type,
    Difficulty Difficulty,
    string TopicName,
    string Text,
    IReadOnlyList<QuestionOptionDto> Options);

public record AttemptSummaryRowDto(
    int AttemptId,
    int QuizId,
    int StudentId,
    string StudentName,
    string StudentCode,
    int AttemptNumber,
    AttemptStatus Status,
    DateTime StartedAtUtc,
    DateTime? SubmittedAtUtc,
    decimal? TotalScore,
    decimal TotalPoints,
    int PendingWrittenCount,
    string RowVersionBase64);

public class QuizDetailDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public string CourseName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public QuizType Type { get; set; }
    public int DurationMinutes { get; set; }
    public decimal TotalPoints { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public int MaxAttempts { get; set; }
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public QuizStatus Status { get; set; }
    public bool IsStructureLocked { get; set; }
    public int AttemptCount { get; set; }
    public IReadOnlyList<QuizQuestionItemDto> Questions { get; set; } = Array.Empty<QuizQuestionItemDto>();
    public IReadOnlyList<AttemptSummaryRowDto> Attempts { get; set; } = Array.Empty<AttemptSummaryRowDto>();
    public IReadOnlyList<AttemptSummaryRowDto> MyAttempts { get; set; } = Array.Empty<AttemptSummaryRowDto>();
}

public class QuizFormDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public QuizType Type { get; set; } = QuizType.Quiz;
    public int DurationMinutes { get; set; } = 30;
    public DateTime StartAtCairo { get; set; }
    public DateTime EndAtCairo { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
}

public class QuizQuestionAddDto
{
    public int QuizId { get; set; }
    public int QuestionId { get; set; }
    public int? Order { get; set; }
    public decimal? PointsOverride { get; set; }
}

public class QuizQuestionUpdateDto
{
    public int QuizId { get; set; }
    public int QuizQuestionId { get; set; }
    public int Order { get; set; }
    public decimal? PointsOverride { get; set; }
}

// Student quiz runner DTOs — deliberately omit QuestionOption.IsCorrect
public record QuizTakeOptionDto(
    int Id,
    string Text,
    int Order);

public class QuizTakeQuestionDto
{
    public int QuestionId { get; set; }
    public int Order { get; set; }
    public QuestionType Type { get; set; }
    public string TopicName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public decimal Points { get; set; }
    public int? SelectedOptionId { get; set; }
    public string? TextAnswer { get; set; }
    public IReadOnlyList<QuizTakeOptionDto> Options { get; set; } = Array.Empty<QuizTakeOptionDto>();
}

public class QuizTakeDto
{
    public int AttemptId { get; set; }
    public int QuizId { get; set; }
    public string QuizTitle { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public int MaxAttempts { get; set; }
    public int DurationMinutes { get; set; }
    public decimal TotalPoints { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public int RemainingSeconds { get; set; }
    public bool IsCompleted { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public string RowVersionBase64 { get; set; } = string.Empty;
    public IReadOnlyList<QuizTakeQuestionDto> Questions { get; set; } = Array.Empty<QuizTakeQuestionDto>();
}

public record StartAttemptOutcomeDto(
    int AttemptId,
    bool IsAlreadyCompleted);

public class AttemptAutosaveDto
{
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public int? SelectedOptionId { get; set; }
    public string? TextAnswer { get; set; }
}

public record AttemptAutosaveResultDto(
    bool Saved,
    bool Expired,
    bool AlreadySubmitted,
    int RemainingSeconds,
    DateTime? SavedAtUtc,
    string? RedirectUrl,
    string Message);

public class AttemptSubmitDto
{
    public int AttemptId { get; set; }
    public bool IsTimeout { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}

public record AttemptAnswerReviewDto(
    int AnswerId,
    int QuestionId,
    int Order,
    QuestionType Type,
    string TopicName,
    string QuestionText,
    decimal MaxPoints,
    int? SelectedOptionId,
    string? SelectedOptionText,
    int? CorrectOptionId,
    string? CorrectOptionText,
    string? TextAnswer,
    bool? IsCorrect,
    decimal? AwardedPoints,
    string? Feedback,
    bool IsPendingManualGrade,
    IReadOnlyList<QuestionOptionDto> Options);

public class AttemptResultDto
{
    public int AttemptId { get; set; }
    public int QuizId { get; set; }
    public string QuizTitle { get; set; } = string.Empty;
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public int AttemptNumber { get; set; }
    public AttemptStatus Status { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? SubmittedAtUtc { get; set; }
    public decimal? TotalScore { get; set; }
    public decimal TotalPoints { get; set; }
    public decimal? Percentage { get; set; }
    public int PendingWrittenCount { get; set; }
    public bool CanReviewAnswers { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
    public IReadOnlyList<AttemptAnswerReviewDto> Answers { get; set; } = Array.Empty<AttemptAnswerReviewDto>();
}

public class WrittenAnswerGradeItemDto
{
    public int AnswerId { get; set; }
    public decimal AwardedPoints { get; set; }
    public string? Feedback { get; set; }
}

public class ManualQuizGradeDto
{
    public int AttemptId { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
    public List<WrittenAnswerGradeItemDto> Items { get; set; } = new();
}

public record GradeDistributionBucketDto(
    string Label,
    int Count,
    decimal Percentage);

public record HardestQuestionDto(
    int QuestionId,
    string TopicName,
    string QuestionText,
    QuestionType Type,
    int TotalAnswers,
    int IncorrectCount,
    decimal ErrorRatePercent,
    decimal AveragePoints,
    decimal MaxPoints);

public class QuizAnalyticsDto
{
    public int QuizId { get; set; }
    public string QuizTitle { get; set; } = string.Empty;
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public decimal TotalPoints { get; set; }
    public int TotalSubmittedAttempts { get; set; }
    public int GradedAttempts { get; set; }
    public int PendingManualAttempts { get; set; }
    public int UniqueStudents { get; set; }
    public decimal AverageScore { get; set; }
    public decimal AveragePercentage { get; set; }
    public decimal MinScore { get; set; }
    public decimal MaxScore { get; set; }
    public IReadOnlyList<GradeDistributionBucketDto> Distribution { get; set; } = Array.Empty<GradeDistributionBucketDto>();
    public IReadOnlyList<HardestQuestionDto> HardestQuestions { get; set; } = Array.Empty<HardestQuestionDto>();
}

public record GradebookColumnDto(
    string Key,
    string Kind,
    int SourceId,
    string Title,
    decimal MaxScore,
    DateTime? DateUtc);

public record GradebookCellDto(
    string ColumnKey,
    decimal? Score,
    decimal MaxScore,
    string StatusLabel,
    string? DetailUrl);

public record GradebookStudentRowDto(
    int StudentId,
    string StudentName,
    string StudentCode,
    Dictionary<string, GradebookCellDto> Cells,
    decimal EarnedTotal,
    decimal PossibleTotal,
    decimal OverallPercentage);

public record ManualGradeItemDto(
    int Id,
    int StudentId,
    string StudentName,
    string StudentCode,
    int GroupId,
    string Title,
    decimal Score,
    decimal MaxScore,
    string? Notes,
    string RowVersionBase64,
    DateTime CreatedAtUtc);

public class ManualGradeFormDto
{
    public int Id { get; set; }
    public int GroupId { get; set; }
    public int StudentId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public decimal MaxScore { get; set; } = 100m;
    public string? Notes { get; set; }
    public string RowVersionBase64 { get; set; } = string.Empty;
}

public class GroupGradebookDto
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string CourseName { get; set; } = string.Empty;
    public string TeacherName { get; set; } = string.Empty;
    public IReadOnlyList<GradebookColumnDto> Columns { get; set; } = Array.Empty<GradebookColumnDto>();
    public IReadOnlyList<GradebookStudentRowDto> Rows { get; set; } = Array.Empty<GradebookStudentRowDto>();
    public IReadOnlyList<ManualGradeItemDto> ManualGrades { get; set; } = Array.Empty<ManualGradeItemDto>();
}

public record StudentGradebookEntryDto(
    string Kind,
    string Title,
    decimal? Score,
    decimal MaxScore,
    string Status,
    DateTime? DateUtc,
    string? Notes,
    string? DetailUrl);

public record StudentGradebookGroupSectionDto(
    int GroupId,
    string GroupName,
    string CourseName,
    string TeacherName,
    IReadOnlyList<StudentGradebookEntryDto> Entries,
    decimal EarnedTotal,
    decimal PossibleTotal,
    decimal Percentage);

public class StudentGradebookDto
{
    public int StudentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;
    public IReadOnlyList<StudentGradebookGroupSectionDto> Groups { get; set; } = Array.Empty<StudentGradebookGroupSectionDto>();
    public decimal OverallEarned { get; set; }
    public decimal OverallPossible { get; set; }
    public decimal OverallPercentage { get; set; }
}
