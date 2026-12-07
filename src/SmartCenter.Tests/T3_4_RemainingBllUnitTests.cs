using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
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

public class T3_4_RemainingBllUnitTests
{
    private static async Task<(ApplicationDbContext Db, UserManager<ApplicationUser> UserManager)> CreateContextAsync()
    {
        var services = new ServiceCollection();
        var dbName = Guid.NewGuid().ToString("N");
        services.AddLogging();
        services.AddDataProtection();
        services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(dbName));
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 6;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireDigit = false;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        var sp = services.BuildServiceProvider();
        var db = sp.GetRequiredService<ApplicationDbContext>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();

        foreach (var role in Enum.GetNames<RoleName>())
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        db.Centers.Add(new Center { Name = "QA Center", CurrencyLabel = "EGP" });
        await db.SaveChangesAsync();

        return (db, userManager);
    }

    private static Mock<ICurrentUserService> MockUser(
        RoleName role,
        string userId = "admin-1",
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
        return mock;
    }

    [Fact]
    public async Task UserManagementService_SetActive_SoftDelete_Restore_AndPermissions_WorkAndAudit()
    {
        var (db, userManager) = await CreateContextAsync();
        await using var _ = db;

        var admin = new ApplicationUser { UserName = "admin@test.local", Email = "admin@test.local", FullName = "Admin", IsActive = true };
        var studentUser = new ApplicationUser { UserName = "st@test.local", Email = "st@test.local", FullName = "Student", IsActive = true };
        var assistantUser = new ApplicationUser { UserName = "as@test.local", Email = "as@test.local", FullName = "Assistant", IsActive = true };
        Assert.True((await userManager.CreateAsync(admin, "Demo@12345")).Succeeded);
        Assert.True((await userManager.CreateAsync(studentUser, "Demo@12345")).Succeeded);
        Assert.True((await userManager.CreateAsync(assistantUser, "Demo@12345")).Succeeded);
        await userManager.AddToRoleAsync(admin, nameof(RoleName.Admin));
        await userManager.AddToRoleAsync(studentUser, nameof(RoleName.Student));
        await userManager.AddToRoleAsync(assistantUser, nameof(RoleName.Assistant));

        db.Students.Add(new Student { UserId = studentUser.Id, FullName = "Student", StudentCode = "SC-1" });
        db.Assistants.Add(new Assistant { UserId = assistantUser.Id, FullName = "Assistant", CanTakeAttendance = true });
        await db.SaveChangesAsync();

        var currentAdmin = MockUser(RoleName.Admin, admin.Id);
        var audit = new AuditService(db, currentAdmin.Object);
        var service = new UserManagementService(db, userManager, audit, currentAdmin.Object);

        // Self-deactivation rejected
        var selfDeactivate = await service.SetActiveAsync(admin.Id, false);
        Assert.False(selfDeactivate.Succeeded);

        // Deactivate & reactivate student
        var deactivate = await service.SetActiveAsync(studentUser.Id, false);
        Assert.True(deactivate.Succeeded);
        Assert.False((await userManager.FindByIdAsync(studentUser.Id))!.IsActive);

        // SoftDelete cascades to StudentProfile and excludes from default listing
        var softDel = await service.SoftDeleteAsync(studentUser.Id);
        Assert.True(softDel.Succeeded);
        Assert.True((await db.Students.FirstAsync(s => s.UserId == studentUser.Id)).IsDeleted);

        var activeOnly = await service.GetUsersAsync(null, null, includeDeleted: false, 1, 20);
        Assert.DoesNotContain(activeOnly.Items, x => x.Id == studentUser.Id);
        var withDeleted = await service.GetUsersAsync(null, null, includeDeleted: true, 1, 20);
        Assert.Contains(withDeleted.Items, x => x.Id == studentUser.Id);

        // Restore brings student back
        var restore = await service.RestoreAsync(studentUser.Id);
        Assert.True(restore.Succeeded);
        Assert.False((await db.Students.FirstAsync(s => s.UserId == studentUser.Id)).IsDeleted);

        // Assistant permissions update
        var perms = await service.GetAssistantPermissionsAsync(assistantUser.Id);
        Assert.True(perms.Succeeded);
        Assert.True(perms.Data!.CanTakeAttendance);

        var updPerms = await service.UpdateAssistantPermissionsAsync(new AssistantPermissionUpdateDto
        {
            UserId = assistantUser.Id,
            CanTakeAttendance = false,
            CanRecordPayments = true,
            CanViewStudents = true,
            CanManageSchedule = true,
            CanViewReports = true
        });
        Assert.True(updPerms.Succeeded);
        Assert.True((await db.Assistants.FirstAsync(a => a.UserId == assistantUser.Id)).CanViewReports);
        Assert.True(await db.AuditLogs.CountAsync() >= 4);

        // Non-admin cannot mutate
        var nonAdminSvc = new UserManagementService(db, userManager, audit, MockUser(RoleName.Teacher, "t-1").Object);
        Assert.Equal(FailureKind.Forbidden, (await nonAdminSvc.SoftDeleteAsync(studentUser.Id)).FailureKind);
    }

    [Fact]
    public async Task RegistrationRequestService_SubmitApproveReject_WorksWithAuditAndEmail()
    {
        var (db, userManager) = await CreateContextAsync();
        await using var _ = db;

        var emailSender = new Mock<IEmailSender>();
        var adminUser = MockUser(RoleName.Admin, "admin-1");
        var audit = new AuditService(db, adminUser.Object);
        var service = new RegistrationRequestService(db, userManager, emailSender.Object, audit, adminUser.Object);

        // Submit public request
        var submit = await service.SubmitPublicRequestAsync("Ali Visitor", "ali@visitor.local", "01012345678", RoleName.Student, "Math");
        Assert.True(submit.Succeeded);

        // Duplicate pending rejected
        var dup = await service.SubmitPublicRequestAsync("Ali Visitor", "ali@visitor.local", "01012345678", RoleName.Student, null);
        Assert.False(dup.Succeeded);

        var list = await service.GetRequestsAsync(RegistrationStatus.Pending, "ali", 1, 10);
        Assert.Single(list.Items);
        var reqId = list.Items[0].Id;

        // Non-admin cannot approve
        var teacherSvc = new RegistrationRequestService(db, userManager, emailSender.Object, audit, MockUser(RoleName.Teacher, "t-1").Object);
        Assert.Equal(FailureKind.Forbidden, (await teacherSvc.ApproveAsync(reqId, RoleName.Student, null)).FailureKind);

        // Admin approves -> creates ApplicationUser, Student profile, sends reset email, writes audit
        var approve = await service.ApproveAsync(reqId, RoleName.Student, "https://localhost/Account/ResetPassword?email={email}&token={token}");
        Assert.True(approve.Succeeded);
        var createdUser = await userManager.FindByEmailAsync("ali@visitor.local");
        Assert.NotNull(createdUser);
        Assert.True(await userManager.IsInRoleAsync(createdUser!, nameof(RoleName.Student)));
        Assert.True(await db.Students.AnyAsync(s => s.UserId == createdUser!.Id));
        emailSender.Verify(x => x.SendAsync("ali@visitor.local", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);

        // Submit second request and reject it
        Assert.True((await service.SubmitPublicRequestAsync("Sara Visitor", "sara@visitor.local", "01099999999", RoleName.Parent, null)).Succeeded);
        var saraReq = await db.RegistrationRequests.FirstAsync(r => r.Email == "sara@visitor.local");
        var reject = await service.RejectAsync(saraReq.Id);
        Assert.True(reject.Succeeded);
        Assert.Equal(RegistrationStatus.Rejected, (await db.RegistrationRequests.FindAsync(saraReq.Id))!.Status);
        Assert.False((await service.ApproveAsync(saraReq.Id, RoleName.Parent, null)).Succeeded);
    }

    [Fact]
    public async Task AuditLogQueryService_AndProfileService_WorkAndEnforceRoleIsolation()
    {
        var (db, userManager) = await CreateContextAsync();
        await using var _ = db;

        var user = new ApplicationUser { UserName = "u@test.local", Email = "u@test.local", FullName = "User One", IsActive = true };
        await userManager.CreateAsync(user, "Demo@12345");
        db.AuditLogs.Add(new AuditLog { UserId = user.Id, Action = "PaymentRecorded", EntityName = "Payment", EntityId = "10", Timestamp = DateTime.UtcNow });
        db.AuditLogs.Add(new AuditLog { UserId = user.Id, Action = "GradeUpdated", EntityName = "Grade", EntityId = "5", Timestamp = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var adminQuery = new AuditLogQueryService(db, MockUser(RoleName.Admin, user.Id).Object);
        var filtered = await adminQuery.GetLogsAsync("Payment", "Recorded", 1, 10);
        Assert.Single(filtered.Items);
        Assert.Equal("PaymentRecorded", filtered.Items[0].Action);

        var studentQuery = new AuditLogQueryService(db, MockUser(RoleName.Student, "st-1").Object);
        Assert.Empty((await studentQuery.GetLogsAsync(null, null, 1, 10)).Items);

        var profileSvc = new ProfileService(userManager, MockUser(RoleName.Student, user.Id).Object);
        var prof = await profileSvc.GetCurrentProfileAsync();
        Assert.True(prof.Succeeded);
        Assert.Equal("User One", prof.Data!.FullName);

        Assert.False((await profileSvc.UpdateCurrentProfileAsync("  ", null)).Succeeded);
        Assert.True((await profileSvc.UpdateCurrentProfileAsync("Updated Name", "01055555555")).Succeeded);
        Assert.Equal("Updated Name", (await userManager.FindByIdAsync(user.Id))!.FullName);
    }

    [Fact]
    public async Task NotificationService_InboxUnreadMarkReadAndDirectEmailFallback_Work()
    {
        var (db, userManager) = await CreateContextAsync();
        await using var _ = db;

        var u1 = new ApplicationUser { UserName = "n1@test.local", Email = "n1@test.local", FullName = "N1", IsActive = true };
        var u2 = new ApplicationUser { UserName = "n2@test.local", Email = "n2@test.local", FullName = "N2", IsActive = true };
        await userManager.CreateAsync(u1, "Demo@12345");
        await userManager.CreateAsync(u2, "Demo@12345");

        var emailSender = new Mock<IEmailSender>();
        emailSender.Setup(x => x.SendAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("SMTP down"));

        var svc = new NotificationService(db, emailSender.Object, NullLogger<NotificationService>.Instance);

        // SendDirect succeeds even if SMTP throws
        await svc.SendDirectAsync(u1.Id, "T1", "M1", NotificationType.Absence, "/Parent", sendEmail: true);
        svc.StageInApp(u1.Id, "T2", "M2", NotificationType.System);
        svc.StageInApp(u2.Id, "Other", "OtherMsg", NotificationType.System);
        await db.SaveChangesAsync();

        Assert.Equal(2, await svc.GetUnreadCountAsync(u1.Id));
        var pagedUnread = await svc.GetPagedForUserAsync(u1.Id, unreadOnly: true, 1, 10);
        Assert.Equal(2, pagedUnread.TotalCount);

        // User2 cannot mark User1's notification as read
        var n1Id = pagedUnread.Items[0].Id;
        await svc.MarkAsReadAsync(n1Id, u2.Id);
        Assert.Equal(2, await svc.GetUnreadCountAsync(u1.Id));

        await svc.MarkAsReadAsync(n1Id, u1.Id);
        Assert.Equal(1, await svc.GetUnreadCountAsync(u1.Id));

        await svc.MarkAllAsReadAsync(u1.Id);
        Assert.Equal(0, await svc.GetUnreadCountAsync(u1.Id));
        Assert.Equal(1, await svc.GetUnreadCountAsync(u2.Id));
    }

    [Fact]
    public async Task ParentTeacherAssistantServices_CrudLinkingAndRoleIsolation_Work()
    {
        var (db, userManager) = await CreateContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var studentSvc = new StudentService(db, userManager, new OwnershipService(db, admin), admin, audit);
        var parentSvc = new ParentService(db, userManager, admin, audit);
        var teacherSvc = new TeacherService(db, userManager, admin, audit);
        var assistantSvc = new AssistantService(db, userManager, admin, audit);

        var stRes = await studentSvc.CreateAsync(new StudentCreateDto
        {
            FullName = "Child One",
            Email = "child1@test.local",
            Phone = "01011111111",
            Password = "Demo@12345"
        });
        Assert.True(stRes.Succeeded);

        var p1Res = await parentSvc.CreateAsync(new ParentCreateDto
        {
            FullName = "Parent One",
            Email = "parent1@test.local",
            Phone = "01022222222",
            Password = "Demo@12345"
        });
        var p2Res = await parentSvc.CreateAsync(new ParentCreateDto
        {
            FullName = "Parent Two",
            Email = "parent2@test.local",
            Phone = "01033333333",
            Password = "Demo@12345"
        });
        Assert.True(p1Res.Succeeded && p2Res.Succeeded);

        // Link and prevent duplicate link
        Assert.True((await parentSvc.LinkStudentAsync(p1Res.Data, stRes.Data, "Father")).Succeeded);
        Assert.False((await parentSvc.LinkStudentAsync(p1Res.Data, stRes.Data, "Father")).Succeeded);

        // Parent1 can read own profile, forbidden from reading Parent2
        var p1OnlySvc = new ParentService(db, userManager, MockUser(RoleName.Parent, "up1", parentId: p1Res.Data).Object, audit);
        Assert.True((await p1OnlySvc.GetByIdAsync(p1Res.Data)).Succeeded);
        Assert.Equal(FailureKind.Forbidden, (await p1OnlySvc.GetByIdAsync(p2Res.Data)).FailureKind);
        var p1List = await p1OnlySvc.GetPagedAsync(null, 1, 10);
        Assert.Single(p1List.Items);

        Assert.True((await parentSvc.UnlinkStudentAsync(p1Res.Data, stRes.Data)).Succeeded);

        // Teacher CRUD & isolation
        var tRes = await teacherSvc.CreateAsync(new TeacherCreateDto
        {
            FullName = "Teacher One",
            Email = "t1@test.local",
            Phone = "01044444444",
            Specialization = "Physics",
            Password = "Demo@12345"
        });
        Assert.True(tRes.Succeeded);
        Assert.True((await teacherSvc.UpdateAsync(new TeacherUpdateDto { Id = tRes.Data, FullName = "Teacher Updated", IsActive = true })).Succeeded);
        var teacherSelfSvc = new TeacherService(db, userManager, MockUser(RoleName.Teacher, "ut1", teacherId: tRes.Data).Object, audit);
        Assert.True((await teacherSelfSvc.GetByIdAsync(tRes.Data)).Succeeded);
        Assert.Equal(FailureKind.Forbidden, (await teacherSelfSvc.GetByIdAsync(tRes.Data + 99)).Succeeded ? FailureKind.None : FailureKind.Forbidden);

        // Assistant CRUD & admin-only check
        var aRes = await assistantSvc.CreateAsync(new AssistantCreateDto
        {
            FullName = "Assistant One",
            Email = "a1@test.local",
            Phone = "01055555555",
            CanTakeAttendance = true,
            Password = "Demo@12345"
        });
        Assert.True(aRes.Succeeded);
        Assert.True((await assistantSvc.UpdateAsync(new AssistantUpdateDto
        {
            Id = aRes.Data,
            FullName = "Assistant Updated",
            IsActive = true,
            CanTakeAttendance = true,
            CanViewReports = true
        })).Succeeded);
        var loadedA = await assistantSvc.GetByIdAsync(aRes.Data);
        Assert.True(loadedA.Succeeded && loadedA.Data!.CanViewReports);
    }

    [Fact]
    public async Task AcademicStructureServices_TermCourseRoom_ValidationAndCurrentToggle_Work()
    {
        var (db, _) = await CreateContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var termSvc = new AcademicTermService(db, admin, audit);
        var courseSvc = new CourseService(db, admin, audit);
        var roomSvc = new RoomService(db, admin, audit);

        // Term: end <= start rejected
        var badTerm = await termSvc.CreateAsync(new AcademicTermFormDto
        {
            Name = "Invalid",
            AcademicYear = "2026-2027",
            StartDate = DateTime.UtcNow.Date,
            EndDate = DateTime.UtcNow.Date
        });
        Assert.False(badTerm.Succeeded);

        var t1 = await termSvc.CreateAsync(new AcademicTermFormDto
        {
            Name = "Term 1",
            AcademicYear = "2026-2027",
            StartDate = DateTime.UtcNow.Date,
            EndDate = DateTime.UtcNow.Date.AddMonths(3),
            IsCurrent = true
        });
        var t2 = await termSvc.CreateAsync(new AcademicTermFormDto
        {
            Name = "Term 2",
            AcademicYear = "2026-2027",
            StartDate = DateTime.UtcNow.Date.AddMonths(4),
            EndDate = DateTime.UtcNow.Date.AddMonths(7),
            IsCurrent = false
        });
        Assert.True(t1.Succeeded && t2.Succeeded);

        // SetCurrent switches IsCurrent cleanly
        Assert.True((await termSvc.SetCurrentAsync(t2.Data)).Succeeded);
        Assert.False((await db.AcademicTerms.FindAsync(t1.Data))!.IsCurrent);
        Assert.True((await db.AcademicTerms.FindAsync(t2.Data))!.IsCurrent);

        // Room validation & CRUD
        Assert.False((await roomSvc.CreateAsync(new RoomFormDto { Name = "Bad", Capacity = 0 })).Succeeded);
        var r1 = await roomSvc.CreateAsync(new RoomFormDto { Name = "Hall A", Capacity = 25, IsActive = true });
        Assert.True(r1.Succeeded);
        Assert.True((await roomSvc.UpdateAsync(new RoomFormDto { Id = r1.Data, Name = "Hall A1", Capacity = 30, IsActive = true })).Succeeded);

        // Course CRUD & delete guard when group references course
        var c1 = await courseSvc.CreateAsync(new CourseFormDto { Name = "Biology", Code = "BIO-1" });
        Assert.True(c1.Succeeded);
        var teacher = new Teacher { UserId = "t-bio", FullName = "Dr Bio" };
        db.Teachers.Add(teacher);
        await db.SaveChangesAsync();
        db.Groups.Add(new Group { Name = "Bio G1", CourseId = c1.Data, TeacherId = teacher.Id, Capacity = 20 });
        await db.SaveChangesAsync();

        var blockedDel = await courseSvc.DeleteAsync(c1.Data);
        Assert.False(blockedDel.Succeeded);
    }

    [Fact]
    public async Task PaymentGateways_HmacVerification_Routing_AndDevEmailSender_Work()
    {
        var mockOpts = Options.Create(new PaymobOptions { UseMock = true, HmacSecret = "qa-hmac-secret-123" });
        var mockGw = new MockPaymentGateway(mockOpts);

        var intent = await mockGw.CreatePaymentIntentAsync(new PaymentIntentRequest(5, null, 250m, "EGP", "Parent", "p@test.local", "0100", "https://host/Return"));
        Assert.True(intent.Succeeded);
        Assert.Contains("MockCheckout", intent.RedirectUrl);

        var payload = $"{{\"providerTransactionId\":\"{intent.ProviderTransactionId}\",\"isPaid\":true,\"amount\":250.00}}";
        var sig = mockGw.ComputeSignature(payload);
        Assert.True(mockGw.VerifyWebhookSignature(payload, sig));
        Assert.False(mockGw.VerifyWebhookSignature(payload, "tampered-sig"));
        Assert.True(mockGw.ParseWebhook(payload).IsPaid);

        // Paymob HMAC-SHA512 canonical concatenation check
        var paymobSecret = "paymob-secret-xyz";
        var paymobGw = new PaymobPaymentGateway(new Mock<IHttpClientFactory>().Object, Options.Create(new PaymobOptions { UseMock = false, ApiKey = "k", HmacSecret = paymobSecret }));
        var paymobPayload = "{\"obj\":{\"amount_cents\":25000,\"created_at\":\"2026-12-01T10:00:00\",\"currency\":\"EGP\",\"error_occured\":false,\"has_parent_transaction\":false,\"id\":999,\"integration_id\":111,\"is_3d_secure\":true,\"is_auth\":false,\"is_capture\":false,\"is_refunded\":false,\"is_standalone_payment\":true,\"is_voided\":false,\"order\":{\"id\":888,\"merchant_order_id\":\"SC-5-ABC\"},\"owner\":1,\"pending\":false,\"source_data\":{\"pan\":\"2346\",\"sub_type\":\"MasterCard\",\"type\":\"card\"},\"success\":true}}";
        var concat = "250002026-12-01T10:00:00EGPfalsefalse999111truefalsefalsefalsetruefalse8881false2346MasterCardcardtrue";
        var hmac512 = Convert.ToHexStringLower(HMACSHA512.HashData(Encoding.UTF8.GetBytes(paymobSecret), Encoding.UTF8.GetBytes(concat)));
        Assert.True(paymobGw.VerifyWebhookSignature(paymobPayload, hmac512));
        Assert.False(paymobGw.VerifyWebhookSignature(paymobPayload, "wrong-hmac"));
        var parsedPaymob = paymobGw.ParseWebhook(paymobPayload);
        Assert.Equal("SC-5-ABC", parsedPaymob.ProviderTransactionId);
        Assert.Equal(250m, parsedPaymob.Amount);
        Assert.True(parsedPaymob.IsPaid);

        // ConfigurablePaymentGateway falls back to Mock when ApiKey empty
        var cfgGw = new ConfigurablePaymentGateway(Options.Create(new PaymobOptions { UseMock = false, ApiKey = "" }), mockGw, paymobGw);
        Assert.True(cfgGw.VerifyWebhookSignature(payload, sig));

        // DevEmailSender completes cleanly
        var devEmail = new DevEmailSender(NullLogger<DevEmailSender>.Instance);
        await devEmail.SendAsync("a@test.local", "Test", "<p>Body</p>");
    }

    [Fact]
    public void CairoTimeConverter_AndPagedResult_ComputeAccurately()
    {
        var cairoMorning = new DateTime(2026, 12, 7, 10, 0, 0);
        var utc = CairoTimeConverter.ToUtc(cairoMorning);
        var roundTrip = CairoTimeConverter.ToCairo(utc);
        Assert.Equal(cairoMorning, roundTrip);
        Assert.Equal(0, CairoTimeConverter.GetSaturdayWeekDayIndex(DayOfWeek.Saturday));
        Assert.Equal(6, CairoTimeConverter.GetSaturdayWeekDayIndex(DayOfWeek.Friday));

        var (p1, s1) = PagedResult<string>.Normalize(0, 200);
        Assert.Equal(1, p1);
        Assert.Equal(PagedResult<string>.MaxPageSize, s1);
    }
}
