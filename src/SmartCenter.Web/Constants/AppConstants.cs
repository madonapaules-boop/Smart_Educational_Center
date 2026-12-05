namespace SmartCenter.Web.Constants;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Teacher = "Teacher";
    public const string Assistant = "Assistant";
    public const string Student = "Student";
    public const string Parent = "Parent";

    public const string AdminOrTeacher = Admin + "," + Teacher;
    public const string Staff = Admin + "," + Teacher + "," + Assistant;
}

public static class AssistantPermissions
{
    public const string CanTakeAttendance = "CanTakeAttendance";
    public const string CanRecordPayments = "CanRecordPayments";
    public const string CanViewStudents = "CanViewStudents";
    public const string CanManageSchedule = "CanManageSchedule";
    public const string CanViewReports = "CanViewReports";
}

public static class PolicyNames
{
    public const string CanTakeAttendance = "Policy_CanTakeAttendance";
    public const string CanRecordPayments = "Policy_CanRecordPayments";
    public const string CanViewStudents = "Policy_CanViewStudents";
    public const string CanManageSchedule = "Policy_CanManageSchedule";
    public const string CanViewReports = "Policy_CanViewReports";
}

public static class UploadCategories
{
    public const string Logos = "logos";
    public const string Photos = "photos";
    public const string Lectures = "lectures";
    public const string Submissions = "submissions";
}

public static class ClaimTypesExtra
{
    public const string StudentId = "sc:student_id";
    public const string ParentId = "sc:parent_id";
    public const string TeacherId = "sc:teacher_id";
    public const string AssistantId = "sc:assistant_id";
    public const string FullName = "sc:full_name";
}
