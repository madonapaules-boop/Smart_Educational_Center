namespace SmartCenter.DAL.Enums;

public enum RoleName
{
    Admin = 1,
    Teacher = 2,
    Assistant = 3,
    Student = 4,
    Parent = 5
}

public enum RegistrationStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}

public enum NotificationType
{
    Absence = 1,
    Lecture = 2,
    Assignment = 3,
    SubmissionGraded = 4,
    Quiz = 5,
    Payment = 6,
    Overdue = 7,
    SessionChange = 8,
    RiskAlert = 9,
    Announcement = 10,
    System = 11
}

public enum AnnouncementAudience
{
    Center = 1,
    Group = 2,
    Role = 3
}

public enum RiskLevel
{
    Low = 1,
    Medium = 2,
    High = 3
}

public enum AiMode
{
    Local = 1,
    Advanced = 2
}

public enum AiRequestType
{
    RiskScore = 1,
    SummarizeLecture = 2,
    GenerateQuestions = 3,
    StudyPlan = 4
}
