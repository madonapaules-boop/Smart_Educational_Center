using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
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

public class T3_1_NotificationsParentPaymentTests
{
    private static ApplicationDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public void BuildWhatsAppLink_NormalizesEgyptianPhoneAndEncodesText()
    {
        using var db = CreateDb();
        var service = new NotificationService(db);

        var url = service.BuildWhatsAppLink("01012345678", "مرحباً بكم");

        Assert.StartsWith("https://wa.me/201012345678?text=", url);
        Assert.Contains("%D9%85%D8%B1%D8%AD%D8%A8", url);
    }

    [Fact]
    public async Task AnnouncementService_TeacherCannotPostCenterWide_AndGroupBroadcastNotifiesStudents()
    {
        await using var db = CreateDb();
        var uTeacher = new ApplicationUser { Id = "u-t1", FullName = "T1", Email = "t1@test.local", UserName = "t1@test.local" };
        var uStudent = new ApplicationUser { Id = "u-s1", FullName = "S1", Email = "s1@test.local", UserName = "s1@test.local" };
        db.Users.AddRange(uTeacher, uStudent);

        var course = new Course { Name = "Math" };
        var teacher = new Teacher { UserId = uTeacher.Id, FullName = "T1" };
        var student = new Student { UserId = uStudent.Id, FullName = "S1", StudentCode = "S1" };
        db.Courses.Add(course);
        db.Teachers.Add(teacher);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        var group = new Group { Name = "G1", CourseId = course.Id, TeacherId = teacher.Id, Capacity = 20 };
        db.Groups.Add(group);
        await db.SaveChangesAsync();

        db.Enrollments.Add(new Enrollment { GroupId = group.Id, StudentId = student.Id, Status = EnrollmentStatus.Active });
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.UserId).Returns(uTeacher.Id);
        currentUser.Setup(x => x.TeacherId).Returns(teacher.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Teacher))).Returns(true);

        var ownership = new OwnershipService(db, currentUser.Object);
        var notify = new NotificationService(db);
        var email = new Mock<IEmailSender>();

        var service = new AnnouncementService(
            db, currentUser.Object, ownership, notify, email.Object, NullLogger<AnnouncementService>.Instance);

        var forbidden = await service.CreateAndBroadcastAsync(new AnnouncementCreateDto
        {
            Title = "Center",
            Body = "Body",
            Audience = AnnouncementAudience.Center
        });
        Assert.Equal(FailureKind.Forbidden, forbidden.FailureKind);

        var ok = await service.CreateAndBroadcastAsync(new AnnouncementCreateDto
        {
            Title = "Quiz Tomorrow",
            Body = "Be ready",
            Audience = AnnouncementAudience.Group,
            GroupId = group.Id
        });
        Assert.True(ok.Succeeded);
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == uStudent.Id && n.Type == NotificationType.Announcement));
    }

    [Fact]
    public async Task FeedbackService_EnrolledStudentCanSubmit_UnenrolledForbidden()
    {
        await using var db = CreateDb();
        var course = new Course { Name = "Physics" };
        var teacher = new Teacher { UserId = "u-t", FullName = "T1" };
        var student = new Student { UserId = "u-s", FullName = "S1", StudentCode = "S1" };
        db.Courses.Add(course);
        db.Teachers.Add(teacher);
        db.Students.Add(student);
        await db.SaveChangesAsync();

        var gEnrolled = new Group { Name = "G1", CourseId = course.Id, TeacherId = teacher.Id, Capacity = 20 };
        var gOther = new Group { Name = "G2", CourseId = course.Id, TeacherId = teacher.Id, Capacity = 20 };
        db.Groups.AddRange(gEnrolled, gOther);
        await db.SaveChangesAsync();

        db.Enrollments.Add(new Enrollment { GroupId = gEnrolled.Id, StudentId = student.Id, Status = EnrollmentStatus.Active });
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.StudentId).Returns(student.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Student))).Returns(true);

        var service = new FeedbackService(db, currentUser.Object);

        var fail = await service.SubmitAsync(new StudentFeedbackCreateDto { GroupId = gOther.Id, Rating = 5 });
        Assert.Equal(FailureKind.Forbidden, fail.FailureKind);

        var pass = await service.SubmitAsync(new StudentFeedbackCreateDto { GroupId = gEnrolled.Id, Rating = 5, Comment = "Great!" });
        Assert.True(pass.Succeeded);
        Assert.Equal(1, await db.StudentFeedbacks.CountAsync());
    }

    [Fact]
    public async Task ParentPortalService_EnforcesParentStudentIsolation()
    {
        await using var db = CreateDb();
        var sOwn = new Student { UserId = "u-s1", FullName = "Own Child", StudentCode = "S1" };
        var sOther = new Student { UserId = "u-s2", FullName = "Other Child", StudentCode = "S2" };
        var parent = new Parent { UserId = "u-p1", FullName = "Parent 1", Phone = "010", Email = "p1@test.local" };
        db.Students.AddRange(sOwn, sOther);
        db.Parents.Add(parent);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = parent.Id, StudentId = sOwn.Id, Relationship = "Father" });
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.ParentId).Returns(parent.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Parent))).Returns(true);

        var ownership = new OwnershipService(db, currentUser.Object);
        var portal = new ParentPortalService(db, currentUser.Object, ownership, new NotificationService(db));

        var children = await portal.GetMyChildrenAsync();
        Assert.Single(children);
        Assert.Equal(sOwn.Id, children[0].StudentId);

        var ownProgress = await portal.GetChildProgressAsync(sOwn.Id);
        Assert.True(ownProgress.Succeeded);

        var otherProgress = await portal.GetChildProgressAsync(sOther.Id);
        Assert.Equal(FailureKind.Forbidden, otherProgress.FailureKind);
    }

    [Fact]
    public async Task OnlinePaymentService_InvalidWebhookHmacRejected_AndReplayIsIdempotent()
    {
        await using var db = CreateDb();
        var uStudent = new ApplicationUser { Id = "u-s1", FullName = "S1", Email = "s1@test.local", UserName = "s1@test.local" };
        var uParent = new ApplicationUser { Id = "u-p1", FullName = "P1", Email = "p1@test.local", UserName = "p1@test.local" };
        db.Users.AddRange(uStudent, uParent);

        var course = new Course { Name = "Math" };
        var teacher = new Teacher { UserId = "u-t1", FullName = "T1" };
        var student = new Student { UserId = uStudent.Id, FullName = "S1", StudentCode = "S1" };
        var parent = new Parent { UserId = uParent.Id, FullName = "P1", Phone = "0100", Email = "p1@test.local" };
        var plan = new SubscriptionPlan { Name = "Monthly", BillingMode = PlanBillingMode.Monthly, Amount = 400m };
        db.Courses.Add(course);
        db.Teachers.Add(teacher);
        db.Students.Add(student);
        db.Parents.Add(parent);
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = parent.Id, StudentId = student.Id });
        var group = new Group { Name = "G1", CourseId = course.Id, TeacherId = teacher.Id, Capacity = 20 };
        db.Groups.Add(group);
        await db.SaveChangesAsync();

        var sub = new Subscription { StudentId = student.Id, GroupId = group.Id, PlanId = plan.Id, NetAmount = 400m, Status = SubscriptionStatus.Overdue };
        db.Subscriptions.Add(sub);
        await db.SaveChangesAsync();

        var inst = new Installment { SubscriptionId = sub.Id, DueDate = DateTime.UtcNow.AddDays(-2), Amount = 400m, PaidAmount = 0m, Status = InstallmentStatus.Overdue };
        db.Installments.Add(inst);
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.UserId).Returns(uParent.Id);
        currentUser.Setup(x => x.Email).Returns(uParent.Email);
        currentUser.Setup(x => x.ParentId).Returns(parent.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Parent))).Returns(true);

        var mockGateway = new MockPaymentGateway(Options.Create(new PaymobOptions { UseMock = true, HmacSecret = "test-secret" }));
        var ownership = new OwnershipService(db, currentUser.Object);
        var audit = new AuditService(db, currentUser.Object);
        var notify = new NotificationService(db);
        var email = new Mock<IEmailSender>();

        var service = new OnlinePaymentService(
            db, currentUser.Object, ownership, mockGateway, audit, notify, email.Object, NullLogger<OnlinePaymentService>.Instance);

        // 1. Parent initiates online payment for due installment
        var start = await service.InitiateOnlinePaymentAsync(sub.Id, inst.Id, 400m, "https://localhost");
        Assert.True(start.Succeeded);
        var txId = start.Data!.ProviderTransactionId;

        var payload = JsonSerializer.Serialize(new { providerTransactionId = txId, isPaid = true, amount = 400m });

        // 2. Invalid HMAC must be rejected with zero DB side effects
        var badWebhook = await service.ProcessWebhookAsync(payload, "invalid-signature");
        Assert.Equal(FailureKind.Forbidden, badWebhook.FailureKind);
        Assert.Equal(PaymentStatus.Pending, (await db.Payments.FirstAsync()).Status);

        // 3. Valid HMAC completes payment, creates receipt number, updates installment & subscription, notifies parent
        var validHmac = mockGateway.ComputeSignature(payload);
        var goodWebhook = await service.ProcessWebhookAsync(payload, validHmac);
        Assert.True(goodWebhook.Succeeded);

        var paymentAfter = await db.Payments.FirstAsync();
        Assert.Equal(PaymentStatus.Completed, paymentAfter.Status);
        Assert.False(string.IsNullOrWhiteSpace(paymentAfter.ReceiptNumber));
        Assert.Equal(400m, (await db.Installments.FirstAsync()).PaidAmount);
        Assert.Equal(SubscriptionStatus.Paid, (await db.Subscriptions.FirstAsync()).Status);
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == uParent.Id && n.Type == NotificationType.Payment));

        // 4. Replaying identical webhook must NOT double-credit or create duplicate notifications
        var replay = await service.ProcessWebhookAsync(payload, validHmac);
        Assert.True(replay.Succeeded);
        Assert.Equal(400m, (await db.Installments.FirstAsync()).PaidAmount);
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.UserId == uParent.Id && n.Type == NotificationType.Payment));
    }
}
