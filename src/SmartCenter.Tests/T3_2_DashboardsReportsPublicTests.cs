using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;
using SmartCenter.BLL.Services;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;
using Xunit;

namespace SmartCenter.Tests;

public class T3_2_DashboardsReportsPublicTests
{
    private sealed record SeededData(
        ApplicationDbContext Db,
        Teacher Teacher1,
        Teacher Teacher2,
        Assistant AssistantNoReports,
        Student Student1,
        Student Student2,
        Parent Parent1,
        Parent Parent2,
        Group Group1,
        Group Group2);

    private static async Task<SeededData> CreateSeededAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);
        db.Centers.Add(new Center
        {
            Name = "Smart Center Demo",
            CurrencyLabel = "EGP",
            ContactPhone = "01000000000",
            ContactEmail = "info@smartcenter.local",
            Address = "Cairo"
        });

        var uAdmin = new ApplicationUser { Id = "u-admin", UserName = "admin@t.local", Email = "admin@t.local", FullName = "Admin" };
        var uT1 = new ApplicationUser { Id = "u-t1", UserName = "t1@t.local", Email = "t1@t.local", FullName = "Teacher 1" };
        var uT2 = new ApplicationUser { Id = "u-t2", UserName = "t2@t.local", Email = "t2@t.local", FullName = "Teacher 2" };
        var uA = new ApplicationUser { Id = "u-a1", UserName = "a1@t.local", Email = "a1@t.local", FullName = "Assistant" };
        var uS1 = new ApplicationUser { Id = "u-s1", UserName = "s1@t.local", Email = "s1@t.local", FullName = "Student 1" };
        var uS2 = new ApplicationUser { Id = "u-s2", UserName = "s2@t.local", Email = "s2@t.local", FullName = "Student 2" };
        var uP1 = new ApplicationUser { Id = "u-p1", UserName = "p1@t.local", Email = "p1@t.local", FullName = "Parent 1" };
        var uP2 = new ApplicationUser { Id = "u-p2", UserName = "p2@t.local", Email = "p2@t.local", FullName = "Parent 2" };
        db.Users.AddRange(uAdmin, uT1, uT2, uA, uS1, uS2, uP1, uP2);

        var t1 = new Teacher { UserId = uT1.Id, FullName = "Teacher 1", Specialization = "Math" };
        var t2 = new Teacher { UserId = uT2.Id, FullName = "Teacher 2", Specialization = "Physics" };
        db.Teachers.AddRange(t1, t2);

        var a1 = new Assistant { UserId = uA.Id, FullName = "Assistant", CanTakeAttendance = true, CanViewReports = false };
        db.Assistants.Add(a1);

        var s1 = new Student { UserId = uS1.Id, FullName = "Student 1", StudentCode = "SC-101", QrToken = "QR-101", GradeLevel = "Grade 10" };
        var s2 = new Student { UserId = uS2.Id, FullName = "Student 2", StudentCode = "SC-102", QrToken = "QR-102", GradeLevel = "Grade 10" };
        db.Students.AddRange(s1, s2);

        var p1 = new Parent { UserId = uP1.Id, FullName = "Parent 1", Phone = "0101", Email = "p1@t.local" };
        var p2 = new Parent { UserId = uP2.Id, FullName = "Parent 2", Phone = "0102", Email = "p2@t.local" };
        db.Parents.AddRange(p1, p2);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = p1.Id, StudentId = s1.Id, Relationship = "Father" });
        db.ParentStudents.Add(new ParentStudent { ParentId = p2.Id, StudentId = s2.Id, Relationship = "Mother" });

        var course = new Course { Name = "Math", Code = "M1", GradeLevel = "Grade 10" };
        var room = new Room { Name = "Room A", Capacity = 30 };
        var term = new AcademicTerm { Name = "Term 1", AcademicYear = "2026-2027", StartDate = DateTime.UtcNow.AddDays(-30), EndDate = DateTime.UtcNow.AddDays(60), IsCurrent = true };
        db.Courses.Add(course);
        db.Rooms.Add(room);
        db.AcademicTerms.Add(term);
        await db.SaveChangesAsync();

        var g1 = new Group { Name = "Math G1", CourseId = course.Id, TeacherId = t1.Id, Capacity = 20, IsActive = true };
        var g2 = new Group { Name = "Physics G2", CourseId = course.Id, TeacherId = t2.Id, Capacity = 20, IsActive = true };
        db.Groups.AddRange(g1, g2);
        await db.SaveChangesAsync();

        db.GroupSchedules.Add(new GroupSchedule { GroupId = g1.Id, RoomId = room.Id, TermId = term.Id, DayOfWeek = DayOfWeek.Saturday, StartTime = new TimeSpan(16, 0, 0), EndTime = new TimeSpan(18, 0, 0), IsActive = true });

        db.Enrollments.AddRange(
            new Enrollment { GroupId = g1.Id, StudentId = s1.Id, Status = EnrollmentStatus.Active },
            new Enrollment { GroupId = g2.Id, StudentId = s2.Id, Status = EnrollmentStatus.Active });

        var now = DateTime.UtcNow;
        var ses1 = new Session { GroupId = g1.Id, RoomId = room.Id, StartAtUtc = now.AddMinutes(30), EndAtUtc = now.AddMinutes(90), Status = SessionStatus.Scheduled };
        db.Sessions.Add(ses1);
        await db.SaveChangesAsync();

        db.Attendances.Add(new Attendance { SessionId = ses1.Id, StudentId = s1.Id, Status = AttendanceStatus.Present, CheckedInAt = now });

        var assign1 = new Assignment { GroupId = g1.Id, Title = "HW 1", DueDate = now.AddDays(2), MaxScore = 20m };
        db.Assignments.Add(assign1);
        await db.SaveChangesAsync();

        db.AssignmentSubmissions.Add(new AssignmentSubmission
        {
            AssignmentId = assign1.Id,
            StudentId = s1.Id,
            Status = SubmissionStatus.Graded,
            Score = 18m,
            Feedback = "Great job",
            SubmittedAt = now.AddHours(-1),
            GradedAt = now
        });

        var plan = new SubscriptionPlan { Name = "Monthly Plan", BillingMode = PlanBillingMode.Monthly, Amount = 500m, IsActive = true };
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync();

        var sub = new Subscription { StudentId = s1.Id, GroupId = g1.Id, PlanId = plan.Id, NetAmount = 500m, Status = SubscriptionStatus.Active };
        db.Subscriptions.Add(sub);
        await db.SaveChangesAsync();

        db.Installments.Add(new Installment { SubscriptionId = sub.Id, DueDate = now.AddDays(-5), Amount = 500m, PaidAmount = 300m, Status = InstallmentStatus.Overdue });
        db.Payments.Add(new Payment { SubscriptionId = sub.Id, Amount = 300m, Method = PaymentMethod.Cash, Status = PaymentStatus.Completed, PaidAt = now, ReceiptNumber = "REC-TEST-001" });
        db.Expenses.Add(new Expense { Category = "Rent", Amount = 100m, Date = now, CreatedBy = uAdmin.Id });

        db.StudentRiskSnapshots.Add(new StudentRiskSnapshot { StudentId = s1.Id, Score = 70, Level = RiskLevel.High, ReasonsJson = "[\"Test\"]", ComputedAt = now, Mode = AiMode.Local });
        await db.SaveChangesAsync();

        return new SeededData(db, t1, t2, a1, s1, s2, p1, p2, g1, g2);
    }

    private static ICurrentUserService MockUser(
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

    private static DashboardService BuildDashboardService(ApplicationDbContext db, ICurrentUserService user)
    {
        var ownership = new OwnershipService(db, user);
        var portal = new ParentPortalService(db, user, ownership, new NotificationService(db));
        return new DashboardService(db, user, ownership, portal);
    }

    [Fact]
    public async Task Dashboards_AllFiveRoles_ReturnUsefulScopedData_AndEnforceRoleIsolation()
    {
        var d = await CreateSeededAsync();
        await using var _ = d.Db;

        // 1. Admin
        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var adminSvc = BuildDashboardService(d.Db, adminUser);
        var adminRes = await adminSvc.GetAdminDashboardAsync();
        Assert.True(adminRes.Succeeded);
        Assert.Equal(2, adminRes.Data!.ActiveStudentsCount);
        Assert.Equal(300m, adminRes.Data.MonthlyIncome);
        Assert.Equal(200m, adminRes.Data.OverdueTotal);
        Assert.Equal(1, adminRes.Data.HighRiskStudentsCount);

        // 2. Teacher (sees only Group1)
        var teacherSvc = BuildDashboardService(d.Db, MockUser(RoleName.Teacher, "u-t1", teacherId: d.Teacher1.Id));
        var teacherRes = await teacherSvc.GetTeacherDashboardAsync();
        Assert.True(teacherRes.Succeeded);
        Assert.Equal(1, teacherRes.Data!.OwnGroupsCount);
        Assert.Equal(1, teacherRes.Data.AtRiskStudentsCount);
        Assert.Equal(FailureKind.Forbidden, (await teacherSvc.GetAdminDashboardAsync()).FailureKind);

        // 3. Assistant (respects permission flags)
        var asstSvc = BuildDashboardService(d.Db, MockUser(RoleName.Assistant, "u-a1", assistantId: d.AssistantNoReports.Id));
        var asstRes = await asstSvc.GetAssistantDashboardAsync();
        Assert.True(asstRes.Succeeded);
        Assert.True(asstRes.Data!.CanTakeAttendance);
        Assert.False(asstRes.Data.CanViewReports);

        // 4. Student
        var stdSvc = BuildDashboardService(d.Db, MockUser(RoleName.Student, "u-s1", studentId: d.Student1.Id));
        var stdRes = await stdSvc.GetStudentDashboardAsync();
        Assert.True(stdRes.Succeeded);
        Assert.Equal(1, stdRes.Data!.EnrolledGroupsCount);
        Assert.Equal(200m, stdRes.Data.RemainingDues);
        Assert.Single(stdRes.Data.RecentGrades);

        // 5. Parent
        var parSvc = BuildDashboardService(d.Db, MockUser(RoleName.Parent, "u-p1", parentId: d.Parent1.Id));
        var parRes = await parSvc.GetParentDashboardAsync();
        Assert.True(parRes.Succeeded);
        Assert.Single(parRes.Data!.Children);
        Assert.Equal(d.Student1.Id, parRes.Data.Children[0].StudentId);
    }

    [Fact]
    public async Task Reports_ExportPdfAndExcel_ForFinancialAttendanceAndPerformance_AndEnforceScope()
    {
        var d = await CreateSeededAsync();
        await using var _ = d.Db;

        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var adminReportSvc = new ReportService(d.Db, adminUser, new OwnershipService(d.Db, adminUser));
        var pdfSvc = new PdfService(d.Db, new OwnershipService(d.Db, adminUser));

        // Financial Excel & PDF
        var finDto = await adminReportSvc.GetFinancialReportAsync(null, null, null);
        Assert.True(finDto.Succeeded);
        Assert.Equal(300m, finDto.Data!.TotalCollected);
        Assert.Equal(100m, finDto.Data.TotalExpenses);
        Assert.Equal(200m, finDto.Data.NetProfitOrLoss);

        var finXlsx = await adminReportSvc.ExportFinancialExcelAsync(null, null, null);
        Assert.True(finXlsx.Succeeded);
        using (var wb = new XLWorkbook(new MemoryStream(finXlsx.Data!)))
        {
            Assert.True(wb.Worksheets.Contains("Payments"));
        }
        var finPdf = await pdfSvc.GenerateFinancialReportPdfAsync(finDto.Data!);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(finPdf, 0, 4));

        // Attendance Excel & PDF
        var attDto = await adminReportSvc.GetAttendanceReportAsync(null, null, null);
        Assert.True(attDto.Succeeded);
        var attXlsx = await adminReportSvc.ExportAttendanceExcelAsync(null, null, null);
        Assert.True(attXlsx.Succeeded);
        var attPdf = await pdfSvc.GenerateAttendanceReportPdfAsync(attDto.Data!);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(attPdf, 0, 4));

        // Performance Excel & PDF
        var perfDto = await adminReportSvc.GetPerformanceReportAsync(null);
        Assert.True(perfDto.Succeeded);
        var perfXlsx = await adminReportSvc.ExportPerformanceExcelAsync(null);
        Assert.True(perfXlsx.Succeeded);
        var perfPdf = await pdfSvc.GeneratePerformanceReportPdfAsync(perfDto.Data!);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(perfPdf, 0, 4));

        // Authorization: Teacher cannot access financial report or another teacher's group (BR-04)
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: d.Teacher1.Id);
        var t1ReportSvc = new ReportService(d.Db, t1User, new OwnershipService(d.Db, t1User));
        Assert.Equal(FailureKind.Forbidden, (await t1ReportSvc.GetFinancialReportAsync(null, null, null)).FailureKind);
        Assert.Equal(FailureKind.Forbidden, (await t1ReportSvc.GetAttendanceReportAsync(null, null, d.Group2.Id)).FailureKind);

        // Assistant without CanViewReports is forbidden (BR-14)
        var aUser = MockUser(RoleName.Assistant, "u-a1", assistantId: d.AssistantNoReports.Id);
        var aReportSvc = new ReportService(d.Db, aUser, new OwnershipService(d.Db, aUser));
        Assert.Equal(FailureKind.Forbidden, (await aReportSvc.GetFinancialReportAsync(null, null, null)).FailureKind);
    }

    [Fact]
    public async Task StudentProgressReportPdf_AllowsLinkedParent_AndBlocksUnlinkedParent_BR07()
    {
        var d = await CreateSeededAsync();
        await using var _ = d.Db;

        // Linked parent (Parent1 -> Student1) succeeds
        var p1User = MockUser(RoleName.Parent, "u-p1", parentId: d.Parent1.Id);
        var p1Pdf = new PdfService(d.Db, new OwnershipService(d.Db, p1User));
        var pdfBytes = await p1Pdf.GenerateStudentProgressReportAsync(d.Student1.Id);
        Assert.True(pdfBytes.Length > 100);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(pdfBytes, 0, 4));

        // Unlinked parent (Parent2 -> Student1) throws UnauthorizedAccessException (BR-07, NFR3)
        var p2User = MockUser(RoleName.Parent, "u-p2", parentId: d.Parent2.Id);
        var p2Pdf = new PdfService(d.Db, new OwnershipService(d.Db, p2User));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => p2Pdf.GenerateStudentProgressReportAsync(d.Student1.Id));
    }

    [Fact]
    public async Task PublicSite_ReturnsCatalogAndScheduleWithZeroPii_AndCreatesRegistrationRequest()
    {
        var d = await CreateSeededAsync();
        await using var _ = d.Db;

        var publicSvc = new PublicSiteService(d.Db);
        var home = await publicSvc.GetHomeAsync();
        Assert.Equal(1, home.ActiveCoursesCount);
        Assert.Equal(2, home.ActiveTeachersCount);
        Assert.Equal(2, home.ActiveGroupsCount);

        var schedule = await publicSvc.GetScheduleAsync();
        Assert.Single(schedule);
        Assert.Equal("Math G1", schedule[0].GroupName);

        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var userStore = new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(d.Db);
        var userManager = new UserManager<ApplicationUser>(
            userStore,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            new[] { new UserValidator<ApplicationUser>() },
            new[] { new PasswordValidator<ApplicationUser>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);
        var regSvc = new RegistrationRequestService(d.Db, userManager, new Mock<IEmailSender>().Object, new AuditService(d.Db, adminUser), adminUser);
        var regRes = await regSvc.SubmitPublicRequestAsync("Visitor Name", "visitor@test.local", "01099999999", RoleName.Student, "Join Math");
        Assert.True(regRes.Succeeded);
        Assert.Equal(1, await d.Db.RegistrationRequests.CountAsync(r => r.Email == "visitor@test.local" && r.Status == RegistrationStatus.Pending));
    }

    [Fact]
    public async Task BackupExport_AdminProducesZipExcludingPasswordHashes_AndLogsAudit_NonAdminForbidden()
    {
        var d = await CreateSeededAsync();
        await using var _ = d.Db;

        var teacherUser = MockUser(RoleName.Teacher, "u-t1", teacherId: d.Teacher1.Id);
        var teacherBackup = new BackupService(d.Db, teacherUser, new AuditService(d.Db, teacherUser));
        Assert.Equal(FailureKind.Forbidden, (await teacherBackup.ExportDatabaseBackupAsync()).FailureKind);

        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var adminBackup = new BackupService(d.Db, adminUser, new AuditService(d.Db, adminUser));
        var exportRes = await adminBackup.ExportDatabaseBackupAsync("127.0.0.1");
        Assert.True(exportRes.Succeeded);
        Assert.EndsWith(".zip", exportRes.Data!.FileName);

        using var zip = new ZipArchive(new MemoryStream(exportRes.Data.ZipBytes), ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("Students.json"));
        Assert.NotNull(zip.GetEntry("_manifest.json"));

        var usersEntry = zip.GetEntry("UsersSanitized.json");
        Assert.NotNull(usersEntry);
        using var reader = new StreamReader(usersEntry!.Open());
        var usersJson = await reader.ReadToEndAsync();
        Assert.DoesNotContain("PasswordHash", usersJson);

        Assert.True(await d.Db.AuditLogs.AnyAsync(a => a.Action == "BackupExported"));
    }
}
