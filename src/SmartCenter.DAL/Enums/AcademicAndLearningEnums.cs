namespace SmartCenter.DAL.Enums;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    Late = 3,
    Excused = 4
}

public enum SessionStatus
{
    Scheduled = 1,
    Held = 2,
    Cancelled = 3,
    Rescheduled = 4
}

public enum EnrollmentStatus
{
    Active = 1,
    Transferred = 2,
    Dropped = 3,
    Completed = 4
}

public enum WaitlistStatus
{
    Waiting = 1,
    Promoted = 2,
    Cancelled = 3
}

public enum SubmissionStatus
{
    NotSubmitted = 0,
    Submitted = 1,
    Graded = 2
}

public enum QuestionType
{
    MCQ = 1,
    TrueFalse = 2,
    Written = 3
}

public enum Difficulty
{
    Easy = 1,
    Medium = 2,
    Hard = 3
}

public enum QuizType
{
    Quiz = 1,
    Exam = 2
}

public enum QuizStatus
{
    Draft = 0,
    Published = 1,
    Closed = 2
}

public enum AttemptStatus
{
    InProgress = 1,
    Submitted = 2,
    AutoSubmitted = 3,
    Graded = 4
}
