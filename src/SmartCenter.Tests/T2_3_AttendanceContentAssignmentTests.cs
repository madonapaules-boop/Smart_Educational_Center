using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.BLL.Services;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;
using Xunit;

namespace SmartCenter.Tests;

public class T2_3_AttendanceContentAssignmentTests
{
    private sealed record SeededGraph(
        ApplicationDbContext Db,
        Teacher Teacher1,
        Teacher Teacher2,
        Assistant AssistantWithPerm,
        Assistant AssistantNoPerm,
        Student Student1,
        Student Student2,
        Student UnenrolledStudent,
        Parent Parent1,
        Group Group1,
        Session Session1);

    private static async Task<SeededGraph> CreateSeededContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);
        db.Centers.Add(new Center { Name = "Test Center" });

        var uT1 = new ApplicationUser { Id = "u-t1", UserName = "t1@test.local", Email = "t1@test.local", FullName = "Teacher One" };
        var uT2 = new ApplicationUser { Id = "u-t2", UserName = "t2@test.local", Email = "t2@test.local", FullName = "Teacher Two" };
        var uA1 = new ApplicationUser { Id = "u-a1", UserName = "a1@test.local", Email = "a1@test.local", FullName = "Assistant Yes" };
        var uA2 = new ApplicationUser { Id = "u-a2", UserName = "a2@test.local", Email = "a2@test.local", FullName = "Assistant No" };
        var uS1 = new ApplicationUser { Id = "u-s1", UserName = "s1@test.local", Email = "s1@test.local", FullName = "Student One" };
        var uS2 = new ApplicationUser { Id = "u-s2", UserName = "s2@test.local", Email = "s2@test.local", FullName = "Student Two" };
        var uS3 = new ApplicationUser { Id = "u-s3", UserName = "s3@test.local", Email = "s3@test.local", FullName = "Student Three" };
        var uP1 = new ApplicationUser { Id = "u-p1", UserName = "p1@test.local", Email = "p1@test.local", FullName = "Parent One" };
        db.Users.AddRange(uT1, uT2, uA1, uA2, uS1, uS2, uS3, uP1);

        var t1 = new Teacher { UserId = uT1.Id, FullName = uT1.FullName };
        var t2 = new Teacher { UserId = uT2.Id, FullName = uT2.FullName };
        db.Teachers.AddRange(t1, t2);

        var a1 = new Assistant { UserId = uA1.Id, FullName = uA1.FullName, CanTakeAttendance = true, CanViewStudents = true };
        var a2 = new Assistant { UserId = uA2.Id, FullName = uA2.FullName, CanTakeAttendance = false, CanViewStudents = false };
        db.Assistants.AddRange(a1, a2);

        var s1 = new Student { UserId = uS1.Id, FullName = uS1.FullName, StudentCode = "SC-001", QrToken = "QR-TOKEN-001" };
        var s2 = new Student { UserId = uS2.Id, FullName = uS2.FullName, StudentCode = "SC-002", QrToken = "QR-TOKEN-002" };
        var s3 = new Student { UserId = uS3.Id, FullName = uS3.FullName, StudentCode = "SC-003", QrToken = "QR-TOKEN-003" };
        db.Students.AddRange(s1, s2, s3);

        var p1 = new Parent { UserId = uP1.Id, FullName = uP1.FullName, Phone = "01000000001", Email = "p1@test.local" };
        db.Parents.Add(p1);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = p1.Id, StudentId = s1.Id, Relationship = "Father" });

        var course = new Course { Name = "Mathematics", Code = "MATH-1" };
        var room = new Room { Name = "Room 101", Capacity = 30 };
        var term = new AcademicTerm { Name = "Term 1", AcademicYear = "2026-2027", StartDate = DateTime.UtcNow.AddDays(-30), EndDate = DateTime.UtcNow.AddDays(60), IsCurrent = true };
        db.Courses.Add(course);
        db.Rooms.Add(room);
        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync();

        var group = new Group { Name = "Math Group A", CourseId = course.Id, TeacherId = t1.Id, Capacity = 20, IsActive = true };
        db.Groups.Add(group);
        await db.SaveChangesAsync();

        db.Enrollments.AddRange(
            new Enrollment { GroupId = group.Id, StudentId = s1.Id, Status = EnrollmentStatus.Active },
            new Enrollment { GroupId = group.Id, StudentId = s2.Id, Status = EnrollmentStatus.Active });

        var session = new Session
        {
            GroupId = group.Id,
            RoomId = room.Id,
            StartAtUtc = DateTime.UtcNow.AddHours(-2),
            EndAtUtc = DateTime.UtcNow,
            Status = SessionStatus.Scheduled
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync();

        return new SeededGraph(db, t1, t2, a1, a2, s1, s2, s3, p1, group, session);
    }

    private static ICurrentUserService MockCurrentUser(
        RoleName role,
        string userId,
        int? studentId = null,
        int? parentId = null,
        int? teacherId = null,
        int? assistantId = null)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.Setup(x => x.IsAuthenticated).Returns(true);
        mock.Setup(x => x.UserId).Returns(userId);
        mock.Setup(x => x.RoleName).Returns(role.ToString());
        mock.Setup(x => x.StudentId).Returns(studentId);
        mock.Setup(x => x.ParentId).Returns(parentId);
        mock.Setup(x => x.TeacherId).Returns(teacherId);
        mock.Setup(x => x.AssistantId).Returns(assistantId);
        mock.Setup(x => x.IsInRole(It.IsAny<string>())).Returns<string>(r => r == role.ToString());
        return mock.Object;
    }

    private static AttendanceService BuildAttendanceService(ApplicationDbContext db, ICurrentUserService user)
    {
        return new AttendanceService(
            db,
            user,
            new OwnershipService(db, user),
            new AuditService(db, user),
            new NotificationService(db),
            NullLogger<AttendanceService>.Instance);
    }

    private static LectureService BuildLectureService(ApplicationDbContext db, ICurrentUserService user)
    {
        return new LectureService(
            db,
            user,
            new OwnershipService(db, user),
            new NotificationService(db));
    }

    private static AssignmentService BuildAssignmentService(ApplicationDbContext db, ICurrentUserService user)
    {
        return new AssignmentService(
            db,
            user,
            new OwnershipService(db, user),
            new AuditService(db, user),
            new NotificationService(db));
    }

    [Fact]
    public async Task QrCheckIn_MarksPresentOnce_AndRejectsUnenrolled_BR03()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var svc = BuildAttendanceService(g.Db, MockCurrentUser(RoleName.Assistant, "u-a1", assistantId: g.AssistantWithPerm.Id));

        // 1. First scan succeeds and marks Present
        var first = await svc.CheckInByQrAsync(g.Session1.Id, g.Student1.QrToken);
        Assert.True(first.Succeeded);
        Assert.Equal("CheckedIn", first.Data!.Status);
        Assert.Equal(1, await g.Db.Attendances.CountAsync(a => a.SessionId == g.Session1.Id && a.StudentId == g.Student1.Id));

        // Session transitions Scheduled -> Held
        var updatedSession = await g.Db.Sessions.FindAsync(g.Session1.Id);
        Assert.Equal(SessionStatus.Held, updatedSession!.Status);

        // 2. Duplicate scan is idempotent and inserts zero duplicate rows
        var duplicate = await svc.CheckInByQrAsync(g.Session1.Id, g.Student1.QrToken);
        Assert.True(duplicate.Succeeded);
        Assert.Equal("AlreadyCheckedIn", duplicate.Data!.Status);
        Assert.Equal(1, await g.Db.Attendances.CountAsync(a => a.SessionId == g.Session1.Id && a.StudentId == g.Student1.Id));

        // 3. Unenrolled student is rejected (BR-03)
        var unenrolled = await svc.CheckInByQrAsync(g.Session1.Id, g.UnenrolledStudent.QrToken);
        Assert.True(unenrolled.Succeeded);
        Assert.Equal("NotEnrolled", unenrolled.Data!.Status);
        Assert.Equal(0, await g.Db.Attendances.CountAsync(a => a.StudentId == g.UnenrolledStudent.Id));

        // 4. Invalid QR token returns InvalidQr
        var invalid = await svc.CheckInByQrAsync(g.Session1.Id, "UNKNOWN-QR");
        Assert.True(invalid.Succeeded);
        Assert.Equal("InvalidQr", invalid.Data!.Status);
    }

    [Fact]
    public async Task ManualAttendance_TriggersParentAlertOnAbsent_AndAuditsEdits_BR03_BR16_D20()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var teacherSvc = BuildAttendanceService(g.Db, MockCurrentUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id));

        // Unenrolled student cannot be marked (BR-03)
        var badSave = await teacherSvc.SaveManualAttendanceAsync(new ManualAttendanceSaveDto
        {
            SessionId = g.Session1.Id,
            Items = [new AttendanceMarkItemDto { StudentId = g.UnenrolledStudent.Id, Status = AttendanceStatus.Present }]
        });
        Assert.False(badSave.Succeeded);
        Assert.Equal(FailureKind.Validation, badSave.FailureKind);

        // Valid mark: Student1 Absent (linked to Parent1), Student2 Present
        var saveRes = await teacherSvc.SaveManualAttendanceAsync(new ManualAttendanceSaveDto
        {
            SessionId = g.Session1.Id,
            Items =
            [
                new AttendanceMarkItemDto { StudentId = g.Student1.Id, Status = AttendanceStatus.Absent, Notes = "Sick" },
                new AttendanceMarkItemDto { StudentId = g.Student2.Id, Status = AttendanceStatus.Present }
            ]
        });
        Assert.True(saveRes.Succeeded);
        Assert.Equal(1, saveRes.Data); // 1 parent absence alert staged

        var parentAlerts = await g.Db.Notifications.Where(n => n.UserId == "u-p1" && n.Type == NotificationType.Absence).ToListAsync();
        Assert.Single(parentAlerts);

        // Editing an existing mark writes AuditLog (BR-16) and never duplicates rows
        var updateRes = await teacherSvc.SaveManualAttendanceAsync(new ManualAttendanceSaveDto
        {
            SessionId = g.Session1.Id,
            Items =
            [
                new AttendanceMarkItemDto { StudentId = g.Student1.Id, Status = AttendanceStatus.Excused, Notes = "Medical note" },
                new AttendanceMarkItemDto { StudentId = g.Student2.Id, Status = AttendanceStatus.Present }
            ]
        });
        Assert.True(updateRes.Succeeded);
        Assert.Equal(2, await g.Db.Attendances.CountAsync(a => a.SessionId == g.Session1.Id));
        Assert.True(await g.Db.AuditLogs.AnyAsync(l => l.EntityName == nameof(Attendance) && l.Action == "AttendanceUpdated"));
    }

    [Fact]
    public async Task Attendance_EnforcesRoleAndPermissionIsolation_BR04_BR14()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        // Assistant without CanTakeAttendance is forbidden (BR-14)
        var noPermSvc = BuildAttendanceService(g.Db, MockCurrentUser(RoleName.Assistant, "u-a2", assistantId: g.AssistantNoPerm.Id));
        var qrDenied = await noPermSvc.CheckInByQrAsync(g.Session1.Id, g.Student1.QrToken);
        Assert.Equal(FailureKind.Forbidden, qrDenied.FailureKind);

        // Other teacher cannot access Group1 session (BR-04)
        var otherTeacherSvc = BuildAttendanceService(g.Db, MockCurrentUser(RoleName.Teacher, "u-t2", teacherId: g.Teacher2.Id));
        var sheetDenied = await otherTeacherSvc.GetAttendanceSheetAsync(g.Session1.Id);
        Assert.Equal(FailureKind.Forbidden, sheetDenied.FailureKind);

        // Student cannot read another student's history (BR-04, BR-07)
        var student1Svc = BuildAttendanceService(g.Db, MockCurrentUser(RoleName.Student, "u-s1", studentId: g.Student1.Id));
        var historyDenied = await student1Svc.GetHistoryPagedAsync(null, g.Student2.Id, null, null, 1, 10);
        Assert.Equal(FailureKind.Forbidden, historyDenied.FailureKind);
    }

    [Fact]
    public async Task Lectures_EnforceGroupVisibility_AndNotifyStudents_BR04()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var teacherSvc = BuildLectureService(g.Db, MockCurrentUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id));
        var createRes = await teacherSvc.CreateAsync(new LectureFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Algebra Ch.1",
            VideoUrl = "https://youtube.com/watch?v=demo123",
            FilePath = "/uploads/lectures/demo.pdf"
        });
        Assert.True(createRes.Succeeded);
        var lectureId = createRes.Data;

        // Enrolled students notified (Part 4.9)
        Assert.Equal(2, await g.Db.Notifications.CountAsync(n => n.Type == NotificationType.Lecture));

        // Enrolled student sees and can download lecture
        var enrolledSvc = BuildLectureService(g.Db, MockCurrentUser(RoleName.Student, "u-s1", studentId: g.Student1.Id));
        var listRes = await enrolledSvc.GetPagedAsync(null, null, 1, 10);
        Assert.Single(listRes.Items);
        var dlOk = await enrolledSvc.GetFileForDownloadAsync(lectureId);
        Assert.True(dlOk.Succeeded);

        // Unenrolled student is blocked (BR-04, BR-07, BR-15)
        var unenrolledSvc = BuildLectureService(g.Db, MockCurrentUser(RoleName.Student, "u-s3", studentId: g.UnenrolledStudent.Id));
        var listEmpty = await unenrolledSvc.GetPagedAsync(null, null, 1, 10);
        Assert.Empty(listEmpty.Items);
        var detailsDenied = await unenrolledSvc.GetByIdAsync(lectureId);
        Assert.Equal(FailureKind.Forbidden, detailsDenied.FailureKind);
        var dlDenied = await unenrolledSvc.GetFileForDownloadAsync(lectureId);
        Assert.Equal(FailureKind.Forbidden, dlDenied.FailureKind);
    }

    [Fact]
    public async Task Assignments_Acceptance_StudentSubmits_TeacherGrades_StudentAndParentSeeResult_BR04_BR10_BR16()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var teacherSvc = BuildAssignmentService(g.Db, MockCurrentUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id));

        // 1. Teacher creates assignment with past deadline so submission tests IsLate = true (D-18)
        var createRes = await teacherSvc.CreateAsync(new AssignmentFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Homework 1",
            Description = "Solve exercises 1..5",
            DueDateCairo = CairoTimeConverter.ToCairo(DateTime.UtcNow.AddHours(-2)),
            MaxScore = 20m,
            AllowResubmission = false
        });
        Assert.True(createRes.Succeeded);
        var assignmentId = createRes.Data;

        // 2. Unenrolled student cannot submit (BR-04)
        var unenrolledSvc = BuildAssignmentService(g.Db, MockCurrentUser(RoleName.Student, "u-s3", studentId: g.UnenrolledStudent.Id));
        var submitDenied = await unenrolledSvc.SubmitAsync(new AssignmentSubmitDto { AssignmentId = assignmentId, TextAnswer = "Sneak" });
        Assert.Equal(FailureKind.Forbidden, submitDenied.FailureKind);

        // 3. Enrolled student submits -> flagged IsLate = true, Status = Submitted
        var studentSvc = BuildAssignmentService(g.Db, MockCurrentUser(RoleName.Student, "u-s1", studentId: g.Student1.Id));
        var submitRes = await studentSvc.SubmitAsync(new AssignmentSubmitDto
        {
            AssignmentId = assignmentId,
            TextAnswer = "My solution",
            FilePath = "/uploads/submissions/solution.pdf"
        });
        Assert.True(submitRes.Succeeded);
        var submissionId = submitRes.Data;

        // Duplicate submission rejected when AllowResubmission == false
        var dupSubmit = await studentSvc.SubmitAsync(new AssignmentSubmitDto { AssignmentId = assignmentId, TextAnswer = "Second try" });
        Assert.False(dupSubmit.Succeeded);
        Assert.Equal(FailureKind.Validation, dupSubmit.FailureKind);

        // Set a RowVersion token so we also verify BR-10 optimistic concurrency in InMemory
        var trackedSub = await g.Db.AssignmentSubmissions.FindAsync(submissionId);
        trackedSub!.RowVersion = new byte[] { 1, 2, 3, 4 };
        await g.Db.SaveChangesAsync();

        // Another student cannot download Student1's private submission file (BR-15)
        var otherStudentSvc = BuildAssignmentService(g.Db, MockCurrentUser(RoleName.Student, "u-s2", studentId: g.Student2.Id));
        var dlDenied = await otherStudentSvc.GetSubmissionFileForDownloadAsync(submissionId);
        Assert.Equal(FailureKind.Forbidden, dlDenied.FailureKind);

        // 4. Stale RowVersion is rejected with Conflict (BR-10)
        var staleGrade = await teacherSvc.GradeSubmissionAsync(new AssignmentGradeDto
        {
            SubmissionId = submissionId,
            Score = 18m,
            Feedback = "Stale",
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 9, 9, 9, 9 })
        });
        Assert.Equal(FailureKind.Conflict, staleGrade.FailureKind);

        // 5. Valid RowVersion grades submission, writes AuditLog, notifies Student + Parent
        var validGrade = await teacherSvc.GradeSubmissionAsync(new AssignmentGradeDto
        {
            SubmissionId = submissionId,
            Score = 18.5m,
            Feedback = "Well done!",
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 })
        });
        Assert.True(validGrade.Succeeded);

        // Student sees graded result & feedback
        var studentDetail = await studentSvc.GetByIdAsync(assignmentId);
        Assert.True(studentDetail.Succeeded);
        Assert.NotNull(studentDetail.Data!.MySubmission);
        Assert.Equal(SubmissionStatus.Graded, studentDetail.Data.MySubmission!.Status);
        Assert.True(studentDetail.Data.MySubmission.IsLate);
        Assert.Equal(18.5m, studentDetail.Data.MySubmission.Score);
        Assert.Equal("Well done!", studentDetail.Data.MySubmission.Feedback);

        // AuditLog + Student/Parent notifications created
        Assert.True(await g.Db.AuditLogs.AnyAsync(a => a.EntityName == nameof(AssignmentSubmission)));
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-s1" && n.Type == NotificationType.SubmissionGraded));
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-p1" && n.Type == NotificationType.SubmissionGraded));
    }

    [Fact]
    public async Task UploadHelper_ValidatesExtensionMimeSize_AndBlocksPathTraversal_BR15()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "sc-upload-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var opts = new UploadOptions { MaxFileSizeBytes = 1024 };

            // 1. Disallowed extension (.exe) rejected
            await using var exeStream = new MemoryStream(Encoding.UTF8.GetBytes("MZ"));
            var exeRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(exeStream, exeStream.Length, "malware.exe", "application/octet-stream", tempRoot, "lectures", opts);
            Assert.False(exeRes.Ok);

            // 2. Disallowed MIME type (text/html) rejected even on .txt
            await using var htmlStream = new MemoryStream(Encoding.UTF8.GetBytes("<script>alert(1)</script>"));
            var htmlRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(htmlStream, htmlStream.Length, "note.txt", "text/html", tempRoot, "submissions", opts);
            Assert.False(htmlRes.Ok);

            // 3. Oversize file rejected
            await using var bigStream = new MemoryStream(new byte[2048]);
            var bigRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(bigStream, bigStream.Length, "big.pdf", "application/pdf", tempRoot, "lectures", opts);
            Assert.False(bigRes.Ok);

            // 4. Valid PDF saved with randomized name under uploads/lectures/
            await using var pdfStream = new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.4 test"));
            var okRes = await LearningUploadStorage.SaveValidatedLearningFileAsync(pdfStream, pdfStream.Length, "original-secret-name.pdf", "application/pdf", tempRoot, "lectures", opts);
            Assert.True(okRes.Ok);
            Assert.StartsWith("/uploads/lectures/", okRes.RelativePath);
            Assert.DoesNotContain("original-secret-name", okRes.RelativePath);

            // 5. Safe resolver succeeds for valid file and rejects path traversal
            var resolvedOk = LearningUploadStorage.ResolveSafeUploadFile(tempRoot, okRes.RelativePath!);
            Assert.True(resolvedOk.Exists);
            Assert.Equal("application/pdf", resolvedOk.ContentType);

            var traversal = LearningUploadStorage.ResolveSafeUploadFile(tempRoot, "/uploads/lectures/../../appsettings.json");
            Assert.False(traversal.Exists);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
