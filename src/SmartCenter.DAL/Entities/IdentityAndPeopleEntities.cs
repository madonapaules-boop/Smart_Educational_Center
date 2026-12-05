using Microsoft.AspNetCore.Identity;
using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Entities;

public class Center : BaseEntity
{
    public string Name { get; set; } = "السنتر التعليمي الذكي";
    public string? LogoPath { get; set; }
    public string? PrimaryColor { get; set; }
    public string? SecondaryColor { get; set; }
    public string? ContactPhone { get; set; }
    public string? ContactEmail { get; set; }
    public string? Address { get; set; }
    public string CurrencyLabel { get; set; } = "EGP";
}

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public int CenterId { get; set; } = 1;
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Student? StudentProfile { get; set; }
    public Teacher? TeacherProfile { get; set; }
    public Assistant? AssistantProfile { get; set; }
    public Parent? ParentProfile { get; set; }
}

public class Student : CenterScopedEntity
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? GradeLevel { get; set; }
    public string? PhotoPath { get; set; }
    public string QrToken { get; set; } = Guid.NewGuid().ToString("N");
    public string StudentCode { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ICollection<ParentStudent> ParentLinks { get; set; } = new List<ParentStudent>();
    public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();
    public ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();
    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();
    public ICollection<StudentRiskSnapshot> RiskSnapshots { get; set; } = new List<StudentRiskSnapshot>();
}

public class Parent : CenterScopedEntity
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Address { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ICollection<ParentStudent> StudentLinks { get; set; } = new List<ParentStudent>();
}

public class ParentStudent : BaseEntity
{
    public int ParentId { get; set; }
    public int StudentId { get; set; }
    public string Relationship { get; set; } = "Guardian";

    public Parent Parent { get; set; } = null!;
    public Student Student { get; set; } = null!;
}

public class Teacher : CenterScopedEntity
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Specialization { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    public ApplicationUser User { get; set; } = null!;
    public ICollection<Group> Groups { get; set; } = new List<Group>();
    public ICollection<TeacherPayRule> PayRules { get; set; } = new List<TeacherPayRule>();
}

public class Assistant : CenterScopedEntity
{
    public string UserId { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }

    // Configurable Assistant Permissions (BR-14)
    public bool CanTakeAttendance { get; set; } = true;
    public bool CanRecordPayments { get; set; }
    public bool CanViewStudents { get; set; } = true;
    public bool CanManageSchedule { get; set; }
    public bool CanViewReports { get; set; }

    public ApplicationUser User { get; set; } = null!;
}

public class RegistrationRequest : CenterScopedEntity
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public RoleName RequestedRole { get; set; } = RoleName.Student;
    public string? Notes { get; set; }
    public RegistrationStatus Status { get; set; } = RegistrationStatus.Pending;
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public ApplicationUser? Reviewer { get; set; }
}
