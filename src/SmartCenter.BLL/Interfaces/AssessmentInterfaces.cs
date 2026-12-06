using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: IN-PROGRESS
// What exists: Service interfaces for Topics & Question Bank, Quizzes/Exams
//              (builder, timed runner, autosave, auto/manual grading, analytics),
//              and Unified Gradebook (group & student).
// ═══════════════════════════════════════════════════════════════════════════

public interface IQuestionBankService
{
    Task<ServiceResult<IReadOnlyList<TopicDto>>> GetTopicsAsync(int? courseId = null, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateTopicAsync(TopicFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateTopicAsync(TopicFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteTopicAsync(int topicId, CancellationToken ct = default);

    Task<ServiceResult<PagedResult<QuestionListItemDto>>> GetQuestionsPagedAsync(
        string? search,
        int? courseId,
        int? topicId,
        QuestionType? type,
        Difficulty? difficulty,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<QuestionDetailDto>> GetQuestionByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateQuestionAsync(QuestionFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateQuestionAsync(QuestionFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> SoftDeleteQuestionAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetCourseOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetTopicOptionsAsync(int? courseId = null, CancellationToken ct = default);
    Task<IReadOnlyList<QuestionListItemDto>> GetBankQuestionsForCourseAsync(int courseId, int? topicId = null, CancellationToken ct = default);
}

public interface IQuizService
{
    Task<PagedResult<QuizListItemDto>> GetPagedAsync(
        string? search,
        int? groupId,
        QuizStatus? status,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default);

    Task<ServiceResult<QuizDetailDto>> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateAsync(QuizFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateAsync(QuizFormDto dto, CancellationToken ct = default);

    Task<ServiceResult> AddQuestionAsync(QuizQuestionAddDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateQuizQuestionAsync(QuizQuestionUpdateDto dto, CancellationToken ct = default);
    Task<ServiceResult> RemoveQuestionAsync(int quizId, int quizQuestionId, CancellationToken ct = default);
    Task<ServiceResult> PublishAsync(int quizId, CancellationToken ct = default);
    Task<ServiceResult> CloseAsync(int quizId, CancellationToken ct = default);

    Task<ServiceResult<StartAttemptOutcomeDto>> StartOrResumeAttemptAsync(int quizId, CancellationToken ct = default);
    Task<ServiceResult<QuizTakeDto>> GetAttemptTakeViewAsync(int attemptId, CancellationToken ct = default);
    Task<ServiceResult<AttemptAutosaveResultDto>> AutosaveAnswerAsync(AttemptAutosaveDto dto, CancellationToken ct = default);
    Task<ServiceResult<AttemptResultDto>> SubmitAttemptAsync(AttemptSubmitDto dto, CancellationToken ct = default);

    Task<ServiceResult<AttemptResultDto>> GetAttemptForGradingAsync(int attemptId, CancellationToken ct = default);
    Task<ServiceResult> GradeWrittenAnswersAsync(ManualQuizGradeDto dto, CancellationToken ct = default);
    Task<ServiceResult<AttemptResultDto>> GetAttemptResultAsync(int attemptId, CancellationToken ct = default);
    Task<ServiceResult<QuizAnalyticsDto>> GetAnalyticsAsync(int quizId, CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleGroupOptionsAsync(CancellationToken ct = default);
}

public interface IGradebookService
{
    Task<ServiceResult<GroupGradebookDto>> GetGroupGradebookAsync(int groupId, CancellationToken ct = default);
    Task<ServiceResult<StudentGradebookDto>> GetStudentGradebookAsync(int? studentId = null, CancellationToken ct = default);
    Task<ServiceResult<ManualGradeFormDto>> GetManualGradeForEditAsync(int gradeId, CancellationToken ct = default);
    Task<ServiceResult<int>> CreateManualGradeAsync(ManualGradeFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> UpdateManualGradeAsync(ManualGradeFormDto dto, CancellationToken ct = default);
    Task<ServiceResult> DeleteManualGradeAsync(int gradeId, CancellationToken ct = default);

    Task<IReadOnlyList<LookupOptionDto>> GetManageableGroupOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetGroupStudentOptionsAsync(int groupId, CancellationToken ct = default);
    Task<IReadOnlyList<LookupOptionDto>> GetAccessibleStudentOptionsAsync(CancellationToken ct = default);
}
