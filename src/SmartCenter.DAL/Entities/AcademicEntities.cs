using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Entities;

public class AcademicTerm : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }

    public ICollection<GroupSchedule> GroupSchedules { get; set; } = new List<GroupSchedule>();
}

public class Course : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Code { get; set; }
    public string? Description { get; set; }
    public string? GradeLevel { get; set; }

    public ICollection<Group> Groups { get; set; } = new List<Group>();
    public ICollection<Topic> Topics { get; set; } = new List<Topic>();
}

public class Room : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public int Capacity { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<GroupSchedule> GroupSchedules { get; set; } = new List<GroupSchedule>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}

public class Group : CenterScopedEntity
{
    public string Name { get; set; } = string.Empty;
    public int CourseId { get; set; }
    public int TeacherId { get; set; }
    public int Capacity { get; set; }
    public string? Level { get; set; }
    public bool IsActive { get; set; } = true;

    public Course Course { get; set; } = null!;
    public Teacher Teacher { get; set; } = null!;
    public ICollection<GroupSchedule> Schedules { get; set; } = new List<GroupSchedule>();
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    public ICollection<WaitlistEntry> WaitlistEntries { get; set; } = new List<WaitlistEntry>();
    public ICollection<Lecture> Lectures { get; set; } = new List<Lecture>();
    public ICollection<Assignment> Assignments { get; set; } = new List<Assignment>();
    public ICollection<Quiz> Quizzes { get; set; } = new List<Quiz>();
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
}

public class GroupSchedule : CenterScopedEntity
{
    public int GroupId { get; set; }
    public int RoomId { get; set; }
    public int TermId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public bool IsActive { get; set; } = true;

    public Group Group { get; set; } = null!;
    public Room Room { get; set; } = null!;
    public AcademicTerm Term { get; set; } = null!;
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}

public class Session : CenterScopedEntity
{
    public int GroupId { get; set; }
    public int? GroupScheduleId { get; set; }
    public int? RoomId { get; set; }
    public DateTime StartAtUtc { get; set; }
    public DateTime EndAtUtc { get; set; }
    public SessionStatus Status { get; set; } = SessionStatus.Scheduled;
    public bool IsMakeup { get; set; }
    public int? OriginalSessionId { get; set; }
    public string? Notes { get; set; }

    public Group Group { get; set; } = null!;
    public GroupSchedule? GroupSchedule { get; set; }
    public Room? Room { get; set; }
    public Session? OriginalSession { get; set; }
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
}

public class Enrollment : CenterScopedEntity
{
    public int GroupId { get; set; }
    public int StudentId { get; set; }
    public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;

    public Group Group { get; set; } = null!;
    public Student Student { get; set; } = null!;
}

public class WaitlistEntry : CenterScopedEntity
{
    public int GroupId { get; set; }
    public int StudentId { get; set; }
    public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
    public WaitlistStatus Status { get; set; } = WaitlistStatus.Waiting;
    public int Position { get; set; }

    public Group Group { get; set; } = null!;
    public Student Student { get; set; } = null!;
}

public class Attendance : CenterScopedEntity
{
    public int SessionId { get; set; }
    public int StudentId { get; set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public DateTime? CheckedInAt { get; set; }
    public string? Notes { get; set; }

    public Session Session { get; set; } = null!;
    public Student Student { get; set; } = null!;
}
