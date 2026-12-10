using System.ComponentModel.DataAnnotations;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.Web.ViewModels;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.4 | Owner: Assessment Engine | Status: DONE
// What exists: ViewModels for Questions/Topics, Quizzes (builder, runner,
//              grading, result review, analytics), and Gradebook (group/student).
// ═══════════════════════════════════════════════════════════════════════════

public class QuestionsIndexViewModel
{
    public PagedResult<QuestionListItemDto> Results { get; set; } = new();
    public IReadOnlyList<TopicDto> Topics { get; set; } = Array.Empty<TopicDto>();
    public string? Search { get; set; }
    public int? CourseId { get; set; }
    public int? TopicId { get; set; }
    public QuestionType? Type { get; set; }
    public Difficulty? Difficulty { get; set; }
    public IReadOnlyList<LookupOptionDto> CourseOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> TopicOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public TopicFormViewModel NewTopic { get; set; } = new();
}

public class TopicFormViewModel
{
    public int Id { get; set; }

    [Required]
    public int CourseId { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;
}

public class QuestionOptionInputViewModel
{
    public int Id { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Order { get; set; }
}

public class QuestionFormViewModel
{
    public int Id { get; set; }

    [Required]
    public int TopicId { get; set; }

    [Required]
    public QuestionType Type { get; set; } = QuestionType.MCQ;

    [Required]
    [StringLength(2000)]
    public string Text { get; set; } = string.Empty;

    [Required]
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;

    [Range(0.25, 1000)]
    public decimal Points { get; set; } = 1m;

    public int CorrectOptionIndex { get; set; }
    public List<QuestionOptionInputViewModel> Options { get; set; } = new();
    public IReadOnlyList<LookupOptionDto> TopicOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> CourseOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class QuizzesIndexViewModel
{
    public PagedResult<QuizListItemDto> Results { get; set; } = new();
    public string? Search { get; set; }
    public int? GroupId { get; set; }
    public QuizStatus? Status { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public bool CanManage { get; set; }
    public bool IsStudent { get; set; }
}

public class QuizFormViewModel
{
    public int Id { get; set; }

    [Required]
    public int GroupId { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public QuizType Type { get; set; } = QuizType.Quiz;

    [Range(1, 300)]
    public int DurationMinutes { get; set; } = 30;

    [Required]
    public DateTime StartAtCairo { get; set; }

    [Required]
    public DateTime EndAtCairo { get; set; }

    [Range(1, 20)]
    public int MaxAttempts { get; set; } = 1;

    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public bool IsStructureLocked { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
}

public class QuizDetailsViewModel
{
    public QuizDetailDto Quiz { get; set; } = new();
    public IReadOnlyList<QuestionListItemDto> BankQuestions { get; set; } = Array.Empty<QuestionListItemDto>();
    public IReadOnlyList<LookupOptionDto> TopicOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public int? SelectedTopicId { get; set; }
    public bool CanManage { get; set; }
    public bool IsStudent { get; set; }
}

public class QuizGradeViewModel
{
    public AttemptResultDto Attempt { get; set; } = new();
    public List<WrittenAnswerGradeItemDto> Items { get; set; } = new();
}

public class GroupGradebookViewModel
{
    public int? GroupId { get; set; }
    public IReadOnlyList<LookupOptionDto> GroupOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public GroupGradebookDto? Gradebook { get; set; }
    public ManualGradeFormViewModel NewManualGrade { get; set; } = new();
}

public class StudentGradebookViewModel
{
    public int? StudentId { get; set; }
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();
    public StudentGradebookDto? Gradebook { get; set; }
    public bool CanChooseStudent { get; set; }
}

public class ManualGradeFormViewModel
{
    public int Id { get; set; }

    [Required]
    public int GroupId { get; set; }

    [Required]
    public int StudentId { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Range(0, 10000)]
    public decimal Score { get; set; }

    [Range(0.5, 10000)]
    public decimal MaxScore { get; set; } = 100m;

    [StringLength(1000)]
    public string? Notes { get; set; }

    public string RowVersionBase64 { get; set; } = string.Empty;
    public IReadOnlyList<LookupOptionDto> StudentOptions { get; set; } = Array.Empty<LookupOptionDto>();
}
