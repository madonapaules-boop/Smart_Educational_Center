using Microsoft.EntityFrameworkCore;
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

public class T3_3_AiModuleTests
{
    private sealed record SeededAiGraph(
        ApplicationDbContext Db,
        Teacher Teacher1,
        Teacher Teacher2,
        Student GoodStudent,
        Student AtRiskStudent,
        Student EmptyStudent,
        Group Group1,
        Topic Topic1,
        Topic OtherTeacherTopic);

    private static async Task<SeededAiGraph> CreateSeededContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);
        db.Centers.Add(new Center { Name = "AI Test Center", CurrencyLabel = "EGP" });

        var adminRole = new IdentityRoleStub { Id = "r-admin", Name = nameof(RoleName.Admin) };
        _ = adminRole;

        var uAdmin = new ApplicationUser { Id = "u-admin", UserName = "admin@test.local", Email = "admin@test.local", FullName = "Admin User", IsActive = true };
        var uT1 = new ApplicationUser { Id = "u-t1", UserName = "t1@test.local", Email = "t1@test.local", FullName = "Teacher One", IsActive = true };
        var uT2 = new ApplicationUser { Id = "u-t2", UserName = "t2@test.local", Email = "t2@test.local", FullName = "Teacher Two", IsActive = true };
        var uS1 = new ApplicationUser { Id = "u-s1", UserName = "s1@test.local", Email = "s1@test.local", FullName = "Omar Good", IsActive = true };
        var uS2 = new ApplicationUser { Id = "u-s2", UserName = "s2@test.local", Email = "s2@test.local", FullName = "Karim AtRisk", IsActive = true };
        var uS3 = new ApplicationUser { Id = "u-s3", UserName = "s3@test.local", Email = "s3@test.local", FullName = "New Student", IsActive = true };
        db.Users.AddRange(uAdmin, uT1, uT2, uS1, uS2, uS3);

        var t1 = new Teacher { UserId = uT1.Id, FullName = uT1.FullName };
        var t2 = new Teacher { UserId = uT2.Id, FullName = uT2.FullName };
        db.Teachers.AddRange(t1, t2);

        var good = new Student { UserId = uS1.Id, FullName = uS1.FullName, Phone = "01011110001", StudentCode = "SC-301", QrToken = "QR-301" };
        var risk = new Student { UserId = uS2.Id, FullName = uS2.FullName, Phone = "01022220002", StudentCode = "SC-302", QrToken = "QR-302" };
        var empty = new Student { UserId = uS3.Id, FullName = uS3.FullName, Phone = "01033330003", StudentCode = "SC-303", QrToken = "QR-303" };
        db.Students.AddRange(good, risk, empty);
        await db.SaveChangesAsync();

        var c1 = new Course { Name = "Physics", Code = "PHYS-3" };
        var c2 = new Course { Name = "Biology", Code = "BIO-3" };
        db.Courses.AddRange(c1, c2);
        await db.SaveChangesAsync();

        var g1 = new Group { Name = "Physics Group 1", CourseId = c1.Id, TeacherId = t1.Id, Capacity = 30, IsActive = true };
        var g2 = new Group { Name = "Biology Group 1", CourseId = c2.Id, TeacherId = t2.Id, Capacity = 30, IsActive = true };
        db.Groups.AddRange(g1, g2);
        await db.SaveChangesAsync();

        db.Enrollments.AddRange(
            new Enrollment { GroupId = g1.Id, StudentId = good.Id, Status = EnrollmentStatus.Active },
            new Enrollment { GroupId = g1.Id, StudentId = risk.Id, Status = EnrollmentStatus.Active },
            new Enrollment { GroupId = g2.Id, StudentId = empty.Id, Status = EnrollmentStatus.Active });

        var topic1 = new Topic { CourseId = c1.Id, Name = "Kinematics" };
        var topicWeak = new Topic { CourseId = c1.Id, Name = "Electromagnetism" };
        var topicOther = new Topic { CourseId = c2.Id, Name = "Genetics" };
        db.Topics.AddRange(topic1, topicWeak, topicOther);

        var now = DateTime.UtcNow;
        var sessions = Enumerable.Range(1, 5).Select(i => new Session
        {
            GroupId = g1.Id,
            StartAtUtc = now.AddDays(-7 * (6 - i)),
            EndAtUtc = now.AddDays(-7 * (6 - i)).AddHours(2),
            Status = SessionStatus.Held
        }).ToList();
        db.Sessions.AddRange(sessions);
        await db.SaveChangesAsync();

        // GoodStudent: 5/5 Present; AtRiskStudent: 4 Absent, 1 Late
        for (var i = 0; i < sessions.Count; i++)
        {
            db.Attendances.Add(new Attendance { SessionId = sessions[i].Id, StudentId = good.Id, Status = AttendanceStatus.Present });
            db.Attendances.Add(new Attendance
            {
                SessionId = sessions[i].Id,
                StudentId = risk.Id,
                Status = i == 0 ? AttendanceStatus.Late : AttendanceStatus.Absent
            });
        }

        // Past-deadline assignment: Good submitted, AtRisk missed
        var hw = new Assignment { GroupId = g1.Id, Title = "Newton Laws HW", DueDate = now.AddDays(-3), MaxScore = 20m };
        db.Assignments.Add(hw);
        await db.SaveChangesAsync();

        db.AssignmentSubmissions.Add(new AssignmentSubmission
        {
            AssignmentId = hw.Id,
            StudentId = good.Id,
            Status = SubmissionStatus.Graded,
            Score = 19m,
            GradedAt = now.AddDays(-2)
        });

        // Grades: Good high (90%), AtRisk dropping sharply (85, 80, 80 -> 45, 40, 35)
        db.Grades.AddRange(
            new Grade { StudentId = good.Id, GroupId = g1.Id, Title = "Eval 1", Score = 90m, MaxScore = 100m, CreatedAt = now.AddDays(-10) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 1", Score = 85m, MaxScore = 100m, CreatedAt = now.AddDays(-30) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 2", Score = 80m, MaxScore = 100m, CreatedAt = now.AddDays(-25) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 3", Score = 80m, MaxScore = 100m, CreatedAt = now.AddDays(-20) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 4", Score = 45m, MaxScore = 100m, CreatedAt = now.AddDays(-10) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 5", Score = 40m, MaxScore = 100m, CreatedAt = now.AddDays(-5) },
            new Grade { StudentId = risk.Id, GroupId = g1.Id, Title = "Eval 6", Score = 35m, MaxScore = 100m, CreatedAt = now.AddDays(-1) });

        // Finance: Good Paid, AtRisk Overdue 100%
        var plan = new SubscriptionPlan { Name = "Monthly", BillingMode = PlanBillingMode.Monthly, Amount = 500m, IsActive = true };
        db.SubscriptionPlans.Add(plan);
        await db.SaveChangesAsync();

        var subGood = new Subscription { StudentId = good.Id, GroupId = g1.Id, PlanId = plan.Id, NetAmount = 500m, Status = SubscriptionStatus.Paid };
        var subRisk = new Subscription { StudentId = risk.Id, GroupId = g1.Id, PlanId = plan.Id, NetAmount = 500m, Status = SubscriptionStatus.Overdue };
        db.Subscriptions.AddRange(subGood, subRisk);
        await db.SaveChangesAsync();

        db.Payments.Add(new Payment { SubscriptionId = subGood.Id, Amount = 500m, Method = PaymentMethod.Cash, Status = PaymentStatus.Completed, ReceiptNumber = "REC-AI-1" });
        db.Installments.Add(new Installment { SubscriptionId = subRisk.Id, DueDate = now.AddDays(-10), Amount = 500m, PaidAmount = 0m, Status = InstallmentStatus.Overdue });

        // Quiz attempts for Study Plan (AtRiskStudent: 100% Kinematics, 0% Electromagnetism)
        var qStrong = new Question { TopicId = topic1.Id, Type = QuestionType.MCQ, Text = "Q1", Points = 10m };
        var qWeak = new Question { TopicId = topicWeak.Id, Type = QuestionType.MCQ, Text = "Q2", Points = 10m };
        db.Questions.AddRange(qStrong, qWeak);

        var quiz = new Quiz { GroupId = g1.Id, Title = "Diagnostic Quiz", TotalPoints = 20m, StartAt = now.AddDays(-5), EndAt = now.AddDays(5), Status = QuizStatus.Published };
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        var attempt = new QuizAttempt { QuizId = quiz.Id, StudentId = risk.Id, StartedAt = now.AddDays(-2), SubmittedAt = now.AddDays(-2).AddMinutes(10), Status = AttemptStatus.Graded, TotalScore = 10m, AttemptNumber = 1 };
        db.QuizAttempts.Add(attempt);
        await db.SaveChangesAsync();

        db.AttemptAnswers.AddRange(
            new AttemptAnswer { AttemptId = attempt.Id, QuestionId = qStrong.Id, IsCorrect = true, AwardedPoints = 10m },
            new AttemptAnswer { AttemptId = attempt.Id, QuestionId = qWeak.Id, IsCorrect = false, AwardedPoints = 0m });
        await db.SaveChangesAsync();

        return new SeededAiGraph(db, t1, t2, good, risk, empty, g1, topic1, topicOther);
    }

    private sealed class IdentityRoleStub
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }

    private static ICurrentUserService MockUser(RoleName role, string userId, int? teacherId = null, int? studentId = null)
    {
        var mock = new Mock<ICurrentUserService>();
        mock.SetupGet(x => x.IsAuthenticated).Returns(true);
        mock.SetupGet(x => x.UserId).Returns(userId);
        mock.SetupGet(x => x.RoleName).Returns(role.ToString());
        mock.SetupGet(x => x.TeacherId).Returns(teacherId);
        mock.SetupGet(x => x.StudentId).Returns(studentId);
        mock.Setup(x => x.IsInRole(It.IsAny<string>()))
            .Returns<string>(r => string.Equals(r, role.ToString(), StringComparison.Ordinal));
        return mock.Object;
    }

    [Fact]
    public async Task LocalRiskScore_FlagsAtRiskWithReasons_AndRespectsInsufficientDataGuard()
    {
        var g = await CreateSeededContextAsync();
        var opts = Options.Create(new AiOptions { Mode = AiMode.Local });
        var local = new LocalAiProvider(opts);
        var advMock = new Mock<IAdvancedAiProvider>(MockBehavior.Strict);

        var aiSvc = new AiService(
            g.Db,
            local,
            advMock.Object,
            new NotificationService(g.Db),
            opts,
            NullLogger<AiService>.Instance);

        // AtRisk student -> High risk (>= 65) with multiple explainable reasons + HighRisk Notification
        var riskResult = await aiSvc.ComputeRiskAsync(g.AtRiskStudent.Id);
        Assert.Equal(AiMode.Local, riskResult.Mode);
        Assert.NotNull(riskResult.Score);
        Assert.True(riskResult.Score >= 65);
        Assert.Equal(RiskLevel.High, riskResult.Level);
        Assert.True(riskResult.Reasons.Count >= 3);
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.Type == NotificationType.RiskAlert && n.UserId == "u-t1"));

        // Good student -> Low risk (< 35)
        var goodResult = await aiSvc.ComputeRiskAsync(g.GoodStudent.Id);
        Assert.Equal(RiskLevel.Low, goodResult.Level);
        Assert.True(goodResult.Score < 35);

        // Empty student -> Insufficient data guard (null score)
        var emptyResult = await aiSvc.ComputeRiskAsync(g.EmptyStudent.Id);
        Assert.Null(emptyResult.Score);
        Assert.Null(emptyResult.Level);
        Assert.Contains("Not enough data", emptyResult.Reasons[0], StringComparison.OrdinalIgnoreCase);

        // Snapshots and AiRequestLogs persisted
        Assert.Equal(3, await g.Db.StudentRiskSnapshots.CountAsync());
        Assert.Equal(3, await g.Db.AiRequestLogs.CountAsync(l => l.Type == AiRequestType.RiskScore && l.Mode == AiMode.Local));
    }

    [Fact]
    public async Task LectureSummarizer_QuestionGenerator_And_StudyPlan_WorkOfflineWithoutApiKey()
    {
        var g = await CreateSeededContextAsync();
        var opts = Options.Create(new AiOptions { Mode = AiMode.Local, ApiKey = null });
        var local = new LocalAiProvider(opts);
        var advMock = new Mock<IAdvancedAiProvider>(MockBehavior.Strict);

        var aiSvc = new AiService(
            g.Db, local, advMock.Object, new NotificationService(g.Db), opts, NullLogger<AiService>.Instance);

        var lectureText =
            "Newton's second law states that acceleration depends directly on net force and inversely on mass. " +
            "Momentum is defined as the product of mass and velocity in closed physical systems. " +
            "Friction opposes relative motion between contacting surfaces and converts kinetic energy into heat. " +
            "Conservation of energy guarantees that total mechanical energy remains constant without external work.";

        var summary = await aiSvc.SummarizeLectureAsync(lectureText);
        Assert.Equal(AiMode.Local, summary.Mode);
        Assert.False(string.IsNullOrWhiteSpace(summary.Summary));
        Assert.NotEmpty(summary.KeyTerms);

        var drafts = await aiSvc.GenerateQuestionsAsync(lectureText, 4, g.Topic1.Id);
        Assert.NotEmpty(drafts);
        Assert.Equal(0, await g.Db.Questions.CountAsync(q => q.IsAiGenerated)); // Not saved until teacher reviews

        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var insightsSvc = new AiInsightsService(g.Db, t1User, aiSvc, new AuditService(g.Db, t1User));

        // Teacher1 cannot save into Teacher2's course topic (BR-04)
        var forbiddenSave = await insightsSvc.SaveReviewedQuestionsAsync(
        [
            new ReviewedAiQuestionSaveDto
            {
                TopicId = g.OtherTeacherTopic.Id,
                Type = QuestionType.MCQ,
                Text = "Biology Q?",
                Options = ["A", "B", "C", "D"],
                CorrectOptionIndex = 0
            }
        ]);
        Assert.Equal(FailureKind.Forbidden, forbiddenSave.FailureKind);

        // Teacher1 saves reviewed draft into own Topic1 -> persisted with IsAiGenerated = true
        var toSave = drafts.Take(2).Select(d => new ReviewedAiQuestionSaveDto
        {
            TopicId = d.TopicId,
            Type = d.Type,
            Difficulty = d.Difficulty,
            Points = 2m,
            Text = d.Text,
            Options = d.Options.ToList(),
            CorrectOptionIndex = d.CorrectOptionIndex
        }).ToList();

        var saveRes = await insightsSvc.SaveReviewedQuestionsAsync(toSave);
        Assert.True(saveRes.Succeeded);
        Assert.Equal(2, saveRes.Data);
        Assert.Equal(2, await g.Db.Questions.CountAsync(q => q.IsAiGenerated && q.TopicId == g.Topic1.Id));

        // Study plan orders weakest topic (Electromagnetism 0%) before strongest (Kinematics 100%)
        var plan = await aiSvc.BuildStudyPlanAsync(g.AtRiskStudent.Id);
        Assert.Equal(AiMode.Local, plan.Mode);
        Assert.Equal(2, plan.Items.Count);
        Assert.Equal("Electromagnetism", plan.Items[0].TopicName);
        Assert.Equal(0m, plan.Items[0].AccuracyPercent);
        Assert.Equal("Kinematics", plan.Items[1].TopicName);
        Assert.Equal(100m, plan.Items[1].AccuracyPercent);
    }

    [Fact]
    public async Task AdvancedMode_FallsBackGracefullyToLocal_AndSendsZeroPii()
    {
        var g = await CreateSeededContextAsync();
        var opts = Options.Create(new AiOptions { Mode = AiMode.Advanced, ApiKey = "test-key-only" });
        var local = new LocalAiProvider(opts);

        StudentRiskMetricsInput? capturedMetrics = null;
        var advMock = new Mock<IAdvancedAiProvider>();
        advMock.Setup(x => x.ComputeRiskAsync(It.IsAny<int>(), It.IsAny<StudentRiskMetricsInput>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .Callback<int, StudentRiskMetricsInput, DateTime, CancellationToken>((_, m, _, _) => capturedMetrics = m)
            .ThrowsAsync(new HttpRequestException("Simulated upstream 429 rate limit"));

        var aiSvc = new AiService(
            g.Db, local, advMock.Object, new NotificationService(g.Db), opts, NullLogger<AiService>.Instance);

        var result = await aiSvc.ComputeRiskAsync(g.AtRiskStudent.Id);

        // Graceful fallback to Local mode
        Assert.Equal(AiMode.Local, result.Mode);
        Assert.Equal(RiskLevel.High, result.Level);
        Assert.NotNull(capturedMetrics); // Only numeric metrics struct is passed to Advanced provider (zero PII)

        var log = await g.Db.AiRequestLogs.OrderByDescending(l => l.Id).FirstAsync();
        Assert.Equal(AiMode.Local, log.Mode);
        Assert.False(log.Success);
        Assert.Contains("Fallback to Local", log.ErrorMessage);
    }

    [Fact]
    public async Task AiInsights_EnforcesRoleAndTeacherGroupScoping_BR04()
    {
        var g = await CreateSeededContextAsync();
        var opts = Options.Create(new AiOptions { Mode = AiMode.Local });
        var aiSvc = new AiService(
            g.Db, new LocalAiProvider(opts), new Mock<IAdvancedAiProvider>().Object,
            new NotificationService(g.Db), opts, NullLogger<AiService>.Instance);

        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var insightsT1 = new AiInsightsService(g.Db, t1User, aiSvc, new AuditService(g.Db, t1User));

        var refreshRes = await insightsT1.RefreshRiskScoresAsync();
        Assert.True(refreshRes.Succeeded);
        Assert.Equal(2, refreshRes.Data); // Only GoodStudent + AtRiskStudent in Teacher1's Group1 (not EmptyStudent in Group2)

        var page = await insightsT1.GetRiskInsightsPagedAsync(null, null, null, 1, 10);
        Assert.True(page.Succeeded);
        Assert.Equal(2, page.Data!.TotalCount);
        Assert.Equal(g.AtRiskStudent.Id, page.Data.Items[0].StudentId); // Highest risk sorted first

        var studentUser = MockUser(RoleName.Student, "u-s1", studentId: g.GoodStudent.Id);
        var insightsStudent = new AiInsightsService(g.Db, studentUser, aiSvc, new AuditService(g.Db, studentUser));
        Assert.Equal(FailureKind.Forbidden, (await insightsStudent.GetRiskInsightsPagedAsync(null, null, null, 1, 10)).FailureKind);
    }
}
