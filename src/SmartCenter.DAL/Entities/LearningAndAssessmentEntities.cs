using System.ComponentModel.DataAnnotations;
using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Entities;

public class Lecture : CenterScopedEntity
{
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? FilePath { get; set; }
    public string? VideoUrl { get; set; }
    public string? TextContent { get; set; }

    public Group Group { get; set; } = null!;
}

public class Assignment : CenterScopedEntity
{
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateTime DueDate { get; set; }
    public decimal MaxScore { get; set; } = 100m;
    public bool AllowResubmission { get; set; }

    public Group Group { get; set; } = null!;
    public ICollection<AssignmentSubmission> Submissions { get; set; } = new List<AssignmentSubmission>();
}

public class AssignmentSubmission : CenterScopedEntity
{
    public int AssignmentId { get; set; }
    public int StudentId { get; set; }
    public string? TextAnswer { get; set; }
    public string? FilePath { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public bool IsLate { get; set; }
    public SubmissionStatus Status { get; set; } = SubmissionStatus.NotSubmitted;
    public decimal? Score { get; set; }
    public string? Feedback { get; set; }
    public string? GradedBy { get; set; }
    public DateTime? GradedAt { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Assignment Assignment { get; set; } = null!;
    public Student Student { get; set; } = null!;
    public ApplicationUser? Grader { get; set; }
}

public class Topic : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public int CourseId { get; set; }

    public Course Course { get; set; } = null!;
    public ICollection<Question> Questions { get; set; } = new List<Question>();
}

public class Question : CenterScopedEntity
{
    public int TopicId { get; set; }
    public QuestionType Type { get; set; } = QuestionType.MCQ;
    public string Text { get; set; } = string.Empty;
    public Difficulty Difficulty { get; set; } = Difficulty.Medium;
    public decimal Points { get; set; } = 1m;
    public int CreatedByTeacherId { get; set; }
    public bool IsAiGenerated { get; set; }
    public bool IsDeleted { get; set; }

    public Topic Topic { get; set; } = null!;
    public Teacher CreatedByTeacher { get; set; } = null!;
    public ICollection<QuestionOption> Options { get; set; } = new List<QuestionOption>();
    public ICollection<QuizQuestion> QuizQuestions { get; set; } = new List<QuizQuestion>();
}

public class QuestionOption : BaseEntity
{
    public int QuestionId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsCorrect { get; set; }
    public int Order { get; set; }

    public Question Question { get; set; } = null!;
}

public class Quiz : CenterScopedEntity
{
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public QuizType Type { get; set; } = QuizType.Quiz;
    public int DurationMinutes { get; set; } = 30;
    public decimal TotalPoints { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public bool ShuffleQuestions { get; set; }
    public bool ShuffleOptions { get; set; }
    public QuizStatus Status { get; set; } = QuizStatus.Draft;

    public Group Group { get; set; } = null!;
    public ICollection<QuizQuestion> QuizQuestions { get; set; } = new List<QuizQuestion>();
    public ICollection<QuizAttempt> Attempts { get; set; } = new List<QuizAttempt>();
}

public class QuizQuestion : BaseEntity
{
    public int QuizId { get; set; }
    public int QuestionId { get; set; }
    public int Order { get; set; }
    public decimal? PointsOverride { get; set; }

    public Quiz Quiz { get; set; } = null!;
    public Question Question { get; set; } = null!;
}

public class QuizAttempt : CenterScopedEntity
{
    public int QuizId { get; set; }
    public int StudentId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public AttemptStatus Status { get; set; } = AttemptStatus.InProgress;
    public decimal? TotalScore { get; set; }
    public int AttemptNumber { get; set; } = 1;

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Quiz Quiz { get; set; } = null!;
    public Student Student { get; set; } = null!;
    public ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();
}

public class AttemptAnswer : BaseEntity
{
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public int? SelectedOptionId { get; set; }
    public string? TextAnswer { get; set; }
    public bool? IsCorrect { get; set; }
    public decimal? AwardedPoints { get; set; }
    public string? Feedback { get; set; }

    public QuizAttempt Attempt { get; set; } = null!;
    public Question Question { get; set; } = null!;
    public QuestionOption? SelectedOption { get; set; }
}

public class Grade : CenterScopedEntity
{
    public int StudentId { get; set; }
    public int GroupId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Score { get; set; }
    public decimal MaxScore { get; set; }
    public string? Notes { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Student Student { get; set; } = null!;
    public Group Group { get; set; } = null!;
}
