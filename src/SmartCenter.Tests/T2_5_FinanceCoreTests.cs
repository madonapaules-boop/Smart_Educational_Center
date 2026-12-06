using System.Text;
using Microsoft.EntityFrameworkCore;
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

public class T2_5_FinanceCoreTests
{
    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public MutableTimeProvider(DateTimeOffset startUtc)
        {
            _utcNow = startUtc;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void AdvanceDays(int days) => _utcNow = _utcNow.AddDays(days);
    }

    private sealed record SeededFinanceGraph(
        ApplicationDbContext Db,
        Teacher Teacher1,
        Assistant AssistantWithPay,
        Assistant AssistantNoPay,
        Student Student1,
        Student Student2,
        Parent Parent1,
        Group Group1);

    private static async Task<SeededFinanceGraph> CreateSeededContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);
        db.Centers.Add(new Center
        {
            Name = "Smart Center Cairo",
            CurrencyLabel = "EGP",
            ContactPhone = "+20 100 000 0000",
            ContactEmail = "finance@smartcenter.local"
        });

        var uAdmin = new ApplicationUser { Id = "u-admin", UserName = "admin@test.local", Email = "admin@test.local", FullName = "Admin" };
        var uT1 = new ApplicationUser { Id = "u-t1", UserName = "t1@test.local", Email = "t1@test.local", FullName = "Teacher One" };
        var uA1 = new ApplicationUser { Id = "u-a1", UserName = "a1@test.local", Email = "a1@test.local", FullName = "Assistant Pay" };
        var uA2 = new ApplicationUser { Id = "u-a2", UserName = "a2@test.local", Email = "a2@test.local", FullName = "Assistant NoPay" };
        var uS1 = new ApplicationUser { Id = "u-s1", UserName = "s1@test.local", Email = "s1@test.local", FullName = "Student One" };
        var uS2 = new ApplicationUser { Id = "u-s2", UserName = "s2@test.local", Email = "s2@test.local", FullName = "Student Two" };
        var uP1 = new ApplicationUser { Id = "u-p1", UserName = "p1@test.local", Email = "p1@test.local", FullName = "Parent One" };
        db.Users.AddRange(uAdmin, uT1, uA1, uA2, uS1, uS2, uP1);

        var t1 = new Teacher { UserId = uT1.Id, FullName = uT1.FullName };
        db.Teachers.Add(t1);

        var a1 = new Assistant { UserId = uA1.Id, FullName = uA1.FullName, CanRecordPayments = true, CanViewStudents = true };
        var a2 = new Assistant { UserId = uA2.Id, FullName = uA2.FullName, CanRecordPayments = false, CanViewStudents = true };
        db.Assistants.AddRange(a1, a2);

        var s1 = new Student { UserId = uS1.Id, FullName = uS1.FullName, StudentCode = "SC-201", QrToken = "QR-201" };
        var s2 = new Student { UserId = uS2.Id, FullName = uS2.FullName, StudentCode = "SC-202", QrToken = "QR-202" };
        db.Students.AddRange(s1, s2);

        var p1 = new Parent { UserId = uP1.Id, FullName = uP1.FullName, Phone = "01099999999", Email = "p1@test.local" };
        db.Parents.Add(p1);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = p1.Id, StudentId = s1.Id, Relationship = "Father" });

        var course = new Course { Name = "Mathematics", Code = "MATH-2" };
        db.Courses.Add(course);
        await db.SaveChangesAsync();

        var group1 = new Group { Name = "Math Group A", CourseId = course.Id, TeacherId = t1.Id, Capacity = 25, IsActive = true };
        db.Groups.Add(group1);
        await db.SaveChangesAsync();

        return new SeededFinanceGraph(db, t1, a1, a2, s1, s2, p1, group1);
    }

    private static ICurrentUserService MockUser(
        RoleName role,
        string userId,
        int? teacherId = null,
        int? assistantId = null,
        int? studentId = null,
        int? parentId = null)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.SetupGet(x => x.IsAuthenticated).Returns(true);
        mock.SetupGet(x => x.UserId).Returns(userId);
        mock.SetupGet(x => x.Email).Returns($"{userId}@test.local");
        mock.SetupGet(x => x.RoleName).Returns(role.ToString());
        mock.SetupGet(x => x.TeacherId).Returns(teacherId);
        mock.SetupGet(x => x.AssistantId).Returns(assistantId);
        mock.SetupGet(x => x.StudentId).Returns(studentId);
        mock.SetupGet(x => x.ParentId).Returns(parentId);
        mock.Setup(x => x.IsInRole(It.IsAny<string>()))
            .Returns<string>(r => string.Equals(r, role.ToString(), StringComparison.Ordinal));
        return mock.Object;
    }

    [Fact]
    public async Task Plans_And_Discounts_Enforce_BR09_NonNegativeNetAmount()
    {
        var g = await CreateSeededContextAsync();
        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var teacherUser = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var emailMock = new Mock<IEmailSender>();

        var planSvcAdmin = new SubscriptionPlanService(g.Db, adminUser, new AuditService(g.Db, adminUser));
        var planSvcTeacher = new SubscriptionPlanService(g.Db, teacherUser, new AuditService(g.Db, teacherUser));

        // Teacher cannot create plans
        var forbiddenPlan = await planSvcTeacher.CreateAsync(new SubscriptionPlanFormDto
        {
            Name = "Unauthorized",
            BillingMode = PlanBillingMode.Monthly,
            Amount = 500m
        });
        Assert.Equal(FailureKind.Forbidden, forbiddenPlan.FailureKind);

        var pMonthly = await planSvcAdmin.CreateAsync(new SubscriptionPlanFormDto
        {
            Name = "Monthly Plan",
            BillingMode = PlanBillingMode.Monthly,
            Amount = 1000m,
            IsActive = true
        });
        Assert.True(pMonthly.Succeeded);

        var subSvc = new SubscriptionService(
            g.Db,
            adminUser,
            new OwnershipService(g.Db, adminUser),
            new AuditService(g.Db, adminUser),
            new NotificationService(g.Db),
            emailMock.Object);

        // BR-09: Discount 60% (600) + Fixed scholarship 500 = 1100 > 1000 -> negative NetAmount rejected
        var negativeRes = await subSvc.CreateAsync(new SubscriptionFormDto
        {
            StudentId = g.Student1.Id,
            GroupId = g.Group1.Id,
            PlanId = pMonthly.Data,
            DiscountType = DiscountType.Percentage,
            DiscountValue = 60m,
            ScholarshipType = DiscountType.Fixed,
            ScholarshipValue = 500m
        });
        Assert.Equal(FailureKind.Validation, negativeRes.FailureKind);

        // Valid: 10% discount (100) + 150 fixed scholarship = 750 NetAmount
        var validRes = await subSvc.CreateAsync(new SubscriptionFormDto
        {
            StudentId = g.Student1.Id,
            GroupId = g.Group1.Id,
            PlanId = pMonthly.Data,
            DiscountType = DiscountType.Percentage,
            DiscountValue = 10m,
            ScholarshipType = DiscountType.Fixed,
            ScholarshipValue = 150m
        });
        Assert.True(validRes.Succeeded);

        var detail = await subSvc.GetByIdAsync(validRes.Data);
        Assert.True(detail.Succeeded);
        Assert.Equal(750m, detail.Data!.NetAmount);
        Assert.Equal(750m, detail.Data.RemainingAmount);
    }

    [Fact]
    public async Task Payments_Installments_Refunds_OverpaymentGuard_And_RowVersion_StayConsistent()
    {
        var g = await CreateSeededContextAsync();
        var startUtc = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new MutableTimeProvider(startUtc);

        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var astPayUser = MockUser(RoleName.Assistant, "u-a1", assistantId: g.AssistantWithPay.Id);
        var astNoPayUser = MockUser(RoleName.Assistant, "u-a2", assistantId: g.AssistantNoPay.Id);
        var emailMock = new Mock<IEmailSender>();

        var plan = new SubscriptionPlan { Name = "Term Plan", BillingMode = PlanBillingMode.PerTerm, Amount = 1000m, IsActive = true };
        g.Db.SubscriptionPlans.Add(plan);
        await g.Db.SaveChangesAsync();

        var subSvcAdmin = new SubscriptionService(
            g.Db, adminUser, new OwnershipService(g.Db, adminUser),
            new AuditService(g.Db, adminUser), new NotificationService(g.Db), emailMock.Object, clock);

        var subRes = await subSvcAdmin.CreateAsync(new SubscriptionFormDto
        {
            StudentId = g.Student1.Id,
            GroupId = g.Group1.Id,
            PlanId = plan.Id
        });
        Assert.True(subRes.Succeeded);
        var subId = subRes.Data;

        // Seed explicit RowVersion for InMemory concurrency simulation
        var trackedSub = await g.Db.Subscriptions.FindAsync(subId);
        trackedSub!.RowVersion = new byte[] { 1, 0, 0, 0 };
        await g.Db.SaveChangesAsync();

        // Generate 3 installments for 1000.00 -> 333.33 + 333.33 + 333.34 = 1000.00
        var genRes = await subSvcAdmin.GenerateInstallmentsAsync(new InstallmentPlanGenerateDto
        {
            SubscriptionId = subId,
            Count = 3,
            FirstDueDateCairo = new DateTime(2026, 12, 5),
            IntervalDays = 30,
            RowVersionBase64 = Convert.ToBase64String(trackedSub.RowVersion)
        });
        Assert.True(genRes.Succeeded);

        var subDetail = (await subSvcAdmin.GetByIdAsync(subId)).Data!;
        Assert.Equal(3, subDetail.Installments.Count);
        Assert.Equal(1000m, subDetail.Installments.Sum(i => i.Amount));
        Assert.Equal(333.34m, subDetail.Installments.Last().Amount);

        // Assistant without CanRecordPayments is forbidden (BR-14)
        var paySvcNoPerm = new PaymentService(
            g.Db, astNoPayUser, new OwnershipService(g.Db, astNoPayUser),
            new AuditService(g.Db, astNoPayUser), new NotificationService(g.Db), clock);
        var noPermRes = await paySvcNoPerm.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = subId,
            Amount = 333.33m,
            Method = PaymentMethod.Cash,
            SubscriptionRowVersionBase64 = subDetail.RowVersionBase64
        });
        Assert.Equal(FailureKind.Forbidden, noPermRes.FailureKind);

        var paySvcAst = new PaymentService(
            g.Db, astPayUser, new OwnershipService(g.Db, astPayUser),
            new AuditService(g.Db, astPayUser), new NotificationService(g.Db), clock);

        // Stale RowVersion returns Conflict (BR-10)
        var stalePay = await paySvcAst.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = subId,
            Amount = 333.33m,
            Method = PaymentMethod.Cash,
            SubscriptionRowVersionBase64 = Convert.ToBase64String(new byte[] { 9, 9, 9, 9 })
        });
        Assert.Equal(FailureKind.Conflict, stalePay.FailureKind);

        // BR-08: Overpayment (> 1000) rejected
        var overPay = await paySvcAst.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = subId,
            Amount = 1000.01m,
            Method = PaymentMethod.Transfer,
            SubscriptionRowVersionBase64 = subDetail.RowVersionBase64
        });
        Assert.Equal(FailureKind.Validation, overPay.FailureKind);

        // Valid partial payment covering installment 1 + part of installment 2 (500.00)
        var p1Res = await paySvcAst.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = subId,
            Amount = 500m,
            Method = PaymentMethod.Wallet,
            Notes = "Vodafone Cash",
            SubscriptionRowVersionBase64 = subDetail.RowVersionBase64
        });
        Assert.True(p1Res.Succeeded);
        var payment1Id = p1Res.Data;

        var afterP1 = (await subSvcAdmin.GetByIdAsync(subId)).Data!;
        Assert.Equal(500m, afterP1.PaidAmount);
        Assert.Equal(500m, afterP1.RemainingAmount);
        Assert.Equal(InstallmentStatus.Paid, afterP1.Installments[0].Status);
        Assert.Equal(InstallmentStatus.PartiallyPaid, afterP1.Installments[1].Status);
        Assert.Equal(InstallmentStatus.Pending, afterP1.Installments[2].Status);

        // Cannot edit subscription NetAmount below already completed payments (500)
        var tooLowEdit = await subSvcAdmin.UpdateAsync(new SubscriptionFormDto
        {
            Id = subId,
            StudentId = g.Student1.Id,
            GroupId = g.Group1.Id,
            PlanId = plan.Id,
            DiscountType = DiscountType.Fixed,
            DiscountValue = 600m, // Net would be 400 < 500 paid
            RowVersionBase64 = afterP1.RowVersionBase64
        });
        Assert.Equal(FailureKind.Validation, tooLowEdit.FailureKind);

        // Pay remaining 500 -> Subscription becomes Paid
        var p2Res = await paySvcAst.RecordPaymentAsync(new PaymentRecordDto
        {
            SubscriptionId = subId,
            Amount = 500m,
            Method = PaymentMethod.Cash,
            SubscriptionRowVersionBase64 = afterP1.RowVersionBase64
        });
        Assert.True(p2Res.Succeeded);

        var afterP2 = (await subSvcAdmin.GetByIdAsync(subId)).Data!;
        Assert.Equal(SubscriptionStatus.Paid, afterP2.Status);
        Assert.Equal(0m, afterP2.RemainingAmount);
        Assert.All(afterP2.Installments, i => Assert.Equal(InstallmentStatus.Paid, i.Status));

        // Seed RowVersion on payment1 for Admin Refund test (D-16, BR-08, BR-10, BR-16)
        var trackedPay1 = await g.Db.Payments.FindAsync(payment1Id);
        trackedPay1!.RowVersion = new byte[] { 7, 7, 7, 7 };
        await g.Db.SaveChangesAsync();

        var paySvcAdmin = new PaymentService(
            g.Db, adminUser, new OwnershipService(g.Db, adminUser),
            new AuditService(g.Db, adminUser), new NotificationService(g.Db), clock);

        // Assistant cannot refund
        Assert.Equal(FailureKind.Forbidden, (await paySvcAst.RefundPaymentAsync(new PaymentRefundDto
        {
            PaymentId = payment1Id,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 7, 7, 7, 7 })
        })).FailureKind);

        // Admin refunds payment1 -> never deleted, status = Refunded, Remaining = 500 again
        var refundRes = await paySvcAdmin.RefundPaymentAsync(new PaymentRefundDto
        {
            PaymentId = payment1Id,
            Reason = "Duplicate transfer",
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 7, 7, 7, 7 })
        });
        Assert.True(refundRes.Succeeded);

        var afterRefund = (await subSvcAdmin.GetByIdAsync(subId)).Data!;
        Assert.Equal(2, afterRefund.Payments.Count); // Payment never deleted (D-16)
        Assert.Equal(500m, afterRefund.PaidAmount);
        Assert.Equal(500m, afterRefund.RemainingAmount);
        Assert.Equal(SubscriptionStatus.Active, afterRefund.Status);
        Assert.True(await g.Db.AuditLogs.AnyAsync(a => a.Action == "PaymentRefunded" && a.EntityId == payment1Id.ToString()));
    }

    [Fact]
    public async Task Overdue_Evaluation_OnRequest_And_Reminder_Trigger_Work_BR12()
    {
        var g = await CreateSeededContextAsync();
        var startUtc = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var clock = new MutableTimeProvider(startUtc);

        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var emailMock = new Mock<IEmailSender>();

        var plan = new SubscriptionPlan { Name = "Monthly", BillingMode = PlanBillingMode.Monthly, Amount = 600m, IsActive = true };
        g.Db.SubscriptionPlans.Add(plan);
        await g.Db.SaveChangesAsync();

        var subSvc = new SubscriptionService(
            g.Db, adminUser, new OwnershipService(g.Db, adminUser),
            new AuditService(g.Db, adminUser), new NotificationService(g.Db), emailMock.Object, clock);

        var subRes = await subSvc.CreateAsync(new SubscriptionFormDto
        {
            StudentId = g.Student1.Id,
            GroupId = g.Group1.Id,
            PlanId = plan.Id
        });
        var subId = subRes.Data;

        await subSvc.GenerateInstallmentsAsync(new InstallmentPlanGenerateDto
        {
            SubscriptionId = subId,
            Count = 2,
            FirstDueDateCairo = new DateTime(2026, 12, 3),
            IntervalDays = 30
        });

        // Initially not overdue (Dec 1 < Dec 3)
        var initialOverdue = await subSvc.GetOverduePagedAsync(null, 1, 10);
        Assert.Equal(0, initialOverdue.TotalCount);

        // Advance time past Dec 3 -> Dec 5; evaluated on request (BR-12)
        clock.AdvanceDays(4);
        var overduePage = await subSvc.GetOverduePagedAsync(null, 1, 10);
        Assert.Equal(1, overduePage.TotalCount);
        Assert.Equal(600m, overduePage.Items[0].RemainingAmount);
        Assert.Equal("01099999999", overduePage.Items[0].ParentPhone);

        // Trigger overdue reminders -> stages in-app notifications for student + linked parent
        var reminderRes = await subSvc.SendOverdueRemindersAsync(subId);
        Assert.True(reminderRes.Succeeded);
        Assert.Equal(1, reminderRes.Data!.OverdueSubscriptionsEvaluated);
        Assert.Equal(2, reminderRes.Data.NotificationsStaged); // Student1 + Parent1

        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-s1" && n.Type == NotificationType.Overdue));
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-p1" && n.Type == NotificationType.Overdue));
    }

    [Fact]
    public async Task PdfService_Generates_Receipt_With_Ownership_Checks()
    {
        var g = await CreateSeededContextAsync();
        var adminUser = MockUser(RoleName.Admin, "u-admin");
        var parent1User = MockUser(RoleName.Parent, "u-p1", parentId: g.Parent1.Id);
        var student2User = MockUser(RoleName.Student, "u-s2", studentId: g.Student2.Id);

        var plan = new SubscriptionPlan { Name = "Monthly", BillingMode = PlanBillingMode.Monthly, Amount = 400m, IsActive = true };
        g.Db.SubscriptionPlans.Add(plan);
        await g.Db.SaveChangesAsync();

        var sub = new Subscription { StudentId = g.Student1.Id, GroupId = g.Group1.Id, PlanId = plan.Id, NetAmount = 400m, Status = SubscriptionStatus.Paid };
        g.Db.Subscriptions.Add(sub);
        await g.Db.SaveChangesAsync();

        var payment = new Payment
        {
            SubscriptionId = sub.Id,
            Amount = 400m,
            Method = PaymentMethod.Cash,
            ReceiptNumber = "REC-TEST-001",
            Status = PaymentStatus.Completed,
            PaidAt = DateTime.UtcNow
        };
        g.Db.Payments.Add(payment);
        await g.Db.SaveChangesAsync();

        // Linked parent can generate receipt PDF
        var pdfParent = new PdfService(g.Db, new OwnershipService(g.Db, parent1User));
        var pdfBytes = await pdfParent.GeneratePaymentReceiptAsync(payment.Id);
        Assert.NotNull(pdfBytes);
        Assert.True(pdfBytes.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray()));

        // Unlinked student2 cannot generate receipt PDF (BR-07)
        var pdfOtherStudent = new PdfService(g.Db, new OwnershipService(g.Db, student2User));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => pdfOtherStudent.GeneratePaymentReceiptAsync(payment.Id));

        // Non-completed payment rejected
        payment.Status = PaymentStatus.Refunded;
        await g.Db.SaveChangesAsync();
        var pdfAdmin = new PdfService(g.Db, new OwnershipService(g.Db, adminUser));
        await Assert.ThrowsAsync<InvalidOperationException>(() => pdfAdmin.GeneratePaymentReceiptAsync(payment.Id));
    }

    [Fact]
    public async Task Expenses_ProfitLoss_And_TeacherPayRules_Compute_Accurately()
    {
        var g = await CreateSeededContextAsync();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero));
        var adminUser = MockUser(RoleName.Admin, "u-admin");

        var plan = new SubscriptionPlan { Name = "Monthly", BillingMode = PlanBillingMode.Monthly, Amount = 1000m, IsActive = true };
        g.Db.SubscriptionPlans.Add(plan);
        await g.Db.SaveChangesAsync();

        var sub = new Subscription { StudentId = g.Student1.Id, GroupId = g.Group1.Id, PlanId = plan.Id, NetAmount = 1000m, Status = SubscriptionStatus.Paid };
        g.Db.Subscriptions.Add(sub);
        await g.Db.SaveChangesAsync();

        g.Db.Payments.AddRange(
            new Payment
            {
                SubscriptionId = sub.Id,
                Amount = 800m,
                Method = PaymentMethod.Cash,
                ReceiptNumber = "REC-PL-1",
                Status = PaymentStatus.Completed,
                PaidAt = new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc)
            },
            new Payment
            {
                SubscriptionId = sub.Id,
                Amount = 200m,
                Method = PaymentMethod.Transfer,
                ReceiptNumber = "REC-PL-2",
                Status = PaymentStatus.Refunded,
                PaidAt = new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc)
            });

        g.Db.Sessions.AddRange(
            new Session { GroupId = g.Group1.Id, StartAtUtc = new DateTime(2026, 12, 2, 14, 0, 0, DateTimeKind.Utc), EndAtUtc = new DateTime(2026, 12, 2, 16, 0, 0, DateTimeKind.Utc), Status = SessionStatus.Held },
            new Session { GroupId = g.Group1.Id, StartAtUtc = new DateTime(2026, 12, 9, 14, 0, 0, DateTimeKind.Utc), EndAtUtc = new DateTime(2026, 12, 9, 16, 0, 0, DateTimeKind.Utc), Status = SessionStatus.Held });
        await g.Db.SaveChangesAsync();

        var expSvc = new ExpenseService(g.Db, adminUser, new AuditService(g.Db, adminUser), clock);
        var expCreate = await expSvc.CreateAsync(new ExpenseFormDto
        {
            Category = "Rent",
            Amount = 350m,
            DateCairo = new DateTime(2026, 12, 4),
            Notes = "December rent share"
        });
        Assert.True(expCreate.Succeeded);

        var plRes = await expSvc.GetProfitLossSummaryAsync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));
        Assert.True(plRes.Succeeded);
        Assert.Equal(800m, plRes.Data!.TotalRevenue);
        Assert.Equal(200m, plRes.Data.TotalRefunded);
        Assert.Equal(350m, plRes.Data.TotalExpenses);
        Assert.Equal(450m, plRes.Data.NetProfitLoss);

        var payRuleSvc = new TeacherPayService(g.Db, adminUser, new AuditService(g.Db, adminUser), clock);
        var rulePercent = await payRuleSvc.CreateRuleAsync(new TeacherPayRuleFormDto
        {
            TeacherId = g.Teacher1.Id,
            GroupId = g.Group1.Id,
            Type = TeacherPayType.Percentage,
            Value = 60m
        });
        Assert.True(rulePercent.Succeeded);

        // Duplicate scope rejected
        var dupRule = await payRuleSvc.CreateRuleAsync(new TeacherPayRuleFormDto
        {
            TeacherId = g.Teacher1.Id,
            GroupId = g.Group1.Id,
            Type = TeacherPayType.FixedPerSession,
            Value = 100m
        });
        Assert.Equal(FailureKind.Validation, dupRule.FailureKind);

        var rulePerSession = await payRuleSvc.CreateRuleAsync(new TeacherPayRuleFormDto
        {
            TeacherId = g.Teacher1.Id,
            GroupId = null,
            Type = TeacherPayType.FixedPerSession,
            Value = 150m
        });
        Assert.True(rulePerSession.Succeeded);

        var payoutRes = await payRuleSvc.GetPayoutReportAsync(new DateTime(2026, 12, 1), new DateTime(2026, 12, 31));
        Assert.True(payoutRes.Succeeded);
        // 60% of 800 = 480; 2 held sessions * 150 = 300 -> total 780
        Assert.Equal(780m, payoutRes.Data!.TotalPayout);
    }
}
