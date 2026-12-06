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

public class T2_4_AssessmentEngineTests
{
    private sealed class MutableTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;

        public MutableTimeProvider(DateTimeOffset startUtc)
        {
            _utcNow = startUtc;
        }

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private sealed record SeededAssessmentGraph(
        ApplicationDbContext Db,
        Teacher Teacher1,
        Teacher Teacher2,
        Assistant Assistant1,
        Student Student1,
        Student Student2,
        Student UnenrolledStudent,
        Parent Parent1,
        Course Course1,
        Group Group1);

    private static async Task<SeededAssessmentGraph> CreateSeededContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);
        db.Centers.Add(new Center { Name = "Assessment Test Center" });

        var uT1 = new ApplicationUser { Id = "u-t1", UserName = "t1@test.local", Email = "t1@test.local", FullName = "Teacher One" };
        var uT2 = new ApplicationUser { Id = "u-t2", UserName = "t2@test.local", Email = "t2@test.local", FullName = "Teacher Two" };
        var uA1 = new ApplicationUser { Id = "u-a1", UserName = "a1@test.local", Email = "a1@test.local", FullName = "Assistant One" };
        var uS1 = new ApplicationUser { Id = "u-s1", UserName = "s1@test.local", Email = "s1@test.local", FullName = "Student One" };
        var uS2 = new ApplicationUser { Id = "u-s2", UserName = "s2@test.local", Email = "s2@test.local", FullName = "Student Two" };
        var uS3 = new ApplicationUser { Id = "u-s3", UserName = "s3@test.local", Email = "s3@test.local", FullName = "Student Three" };
        var uP1 = new ApplicationUser { Id = "u-p1", UserName = "p1@test.local", Email = "p1@test.local", FullName = "Parent One" };
        db.Users.AddRange(uT1, uT2, uA1, uS1, uS2, uS3, uP1);

        var t1 = new Teacher { UserId = uT1.Id, FullName = uT1.FullName };
        var t2 = new Teacher { UserId = uT2.Id, FullName = uT2.FullName };
        db.Teachers.AddRange(t1, t2);

        var a1 = new Assistant { UserId = uA1.Id, FullName = uA1.FullName, CanTakeAttendance = true };
        db.Assistants.Add(a1);

        var s1 = new Student { UserId = uS1.Id, FullName = uS1.FullName, StudentCode = "SC-101", QrToken = "QR-101" };
        var s2 = new Student { UserId = uS2.Id, FullName = uS2.FullName, StudentCode = "SC-102", QrToken = "QR-102" };
        var s3 = new Student { UserId = uS3.Id, FullName = uS3.FullName, StudentCode = "SC-103", QrToken = "QR-103" };
        db.Students.AddRange(s1, s2, s3);

        var p1 = new Parent { UserId = uP1.Id, FullName = uP1.FullName, Phone = "01000000001", Email = "p1@test.local" };
        db.Parents.Add(p1);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = p1.Id, StudentId = s1.Id, Relationship = "Father" });

        var course1 = new Course { Name = "Physics", Code = "PHYS-1" };
        var course2 = new Course { Name = "Chemistry", Code = "CHEM-1" };
        db.Courses.AddRange(course1, course2);
        await db.SaveChangesAsync();

        var group1 = new Group { Name = "Physics Group A", CourseId = course1.Id, TeacherId = t1.Id, Capacity = 20, IsActive = true };
        var group2 = new Group { Name = "Chemistry Group B", CourseId = course2.Id, TeacherId = t2.Id, Capacity = 20, IsActive = true };
        db.Groups.AddRange(group1, group2);
        await db.SaveChangesAsync();

        db.Enrollments.AddRange(
            new Enrollment { GroupId = group1.Id, StudentId = s1.Id, Status = EnrollmentStatus.Active },
            new Enrollment { GroupId = group1.Id, StudentId = s2.Id, Status = EnrollmentStatus.Active });
        await db.SaveChangesAsync();

        return new SeededAssessmentGraph(db, t1, t2, a1, s1, s2, s3, p1, course1, group1);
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

    private static QuestionBankService BuildBank(ApplicationDbContext db, ICurrentUserService user) =>
        new(db, user);

    private static QuizService BuildQuizService(ApplicationDbContext db, ICurrentUserService user, TimeProvider? clock = null) =>
        new(db, user, new OwnershipService(db, user), new AuditService(db, user), new NotificationService(db), clock);

    private static GradebookService BuildGradebook(ApplicationDbContext db, ICurrentUserService user) =>
        new(db, user, new OwnershipService(db, user), new AuditService(db, user), new NotificationService(db));

    [Fact]
    public async Task QuestionBank_ValidatesOptions_EnforcesOwnership_AndSoftDeletes_BR04()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var t1Bank = BuildBank(g.Db, MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id));
        var t2Bank = BuildBank(g.Db, MockUser(RoleName.Teacher, "u-t2", teacherId: g.Teacher2.Id));

        // 1. Create topic in Teacher1's course
        var topicRes = await t1Bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Kinematics" });
        Assert.True(topicRes.Succeeded);
        var topicId = topicRes.Data;

        // 2. Teacher2 cannot create a topic in Teacher1's course (BR-04)
        var t2Topic = await t2Bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Unauthorized" });
        Assert.Equal(FailureKind.Forbidden, t2Topic.FailureKind);

        // 3. MCQ with two correct options is rejected
        var badMcq = await t1Bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.MCQ,
            Text = "SI unit of force?",
            Points = 2m,
            Options =
            [
                new QuestionOptionFormDto { Text = "Newton", IsCorrect = true },
                new QuestionOptionFormDto { Text = "Joule", IsCorrect = true }
            ]
        });
        Assert.False(badMcq.Succeeded);
        Assert.Equal(FailureKind.Validation, badMcq.FailureKind);

        // 4. Valid MCQ succeeds
        var okMcq = await t1Bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.MCQ,
            Text = "SI unit of force?",
            Difficulty = Difficulty.Easy,
            Points = 2m,
            Options =
            [
                new QuestionOptionFormDto { Text = "Newton", IsCorrect = true },
                new QuestionOptionFormDto { Text = "Joule", IsCorrect = false }
            ]
        });
        Assert.True(okMcq.Succeeded);
        var qId = okMcq.Data;

        // 5. Teacher2 cannot soft-delete Teacher1's question
        var t2Delete = await t2Bank.SoftDeleteQuestionAsync(qId);
        Assert.Equal(FailureKind.Forbidden, t2Delete.FailureKind);

        // 6. Teacher1 soft-deletes -> hidden from active list, preserved in DB
        var delRes = await t1Bank.SoftDeleteQuestionAsync(qId);
        Assert.True(delRes.Succeeded);
        var list = await t1Bank.GetQuestionsPagedAsync(null, null, topicId, null, null, 1, 10);
        Assert.True(list.Succeeded);
        Assert.Empty(list.Data!.Items);
        Assert.True(await g.Db.Questions.AnyAsync(q => q.Id == qId && q.IsDeleted));
    }

    [Fact]
    public async Task QuizBuilder_LocksStructureAfterPublishAndAttempts_BR18()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var bank = BuildBank(g.Db, t1User);
        var quizSvc = BuildQuizService(g.Db, t1User, clock);

        var topicRes = await bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Optics" });
        var q1Res = await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicRes.Data,
            Type = QuestionType.TrueFalse,
            Text = "Light travels faster in vacuum than in glass.",
            Points = 5m,
            Options =
            [
                new QuestionOptionFormDto { Text = "True", IsCorrect = true },
                new QuestionOptionFormDto { Text = "False", IsCorrect = false }
            ]
        });
        var q2Res = await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicRes.Data,
            Type = QuestionType.Written,
            Text = "Explain Snell's law.",
            Points = 5m
        });

        var createQuiz = await quizSvc.CreateAsync(new QuizFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Optics Quiz 1",
            Type = QuizType.Quiz,
            DurationMinutes = 15,
            StartAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddMinutes(-10)),
            EndAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddHours(4)),
            MaxAttempts = 1
        });
        Assert.True(createQuiz.Succeeded);
        var quizId = createQuiz.Data;

        // Publishing empty quiz fails
        var emptyPub = await quizSvc.PublishAsync(quizId);
        Assert.Equal(FailureKind.Validation, emptyPub.FailureKind);

        // Add q1 & publish -> TotalPoints = 5, notifies 2 active students
        Assert.True((await quizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = q1Res.Data })).Succeeded);
        var pubOk = await quizSvc.PublishAsync(quizId);
        Assert.True(pubOk.Succeeded);
        Assert.Equal(2, await g.Db.Notifications.CountAsync(n => n.Type == NotificationType.Quiz));

        // BR-18: Cannot add another question after publishing
        var lockedAdd = await quizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = q2Res.Data });
        Assert.Equal(FailureKind.Validation, lockedAdd.FailureKind);

        // BR-18: Cannot mutate DurationMinutes after publishing
        var lockedEdit = await quizSvc.UpdateAsync(new QuizFormDto
        {
            Id = quizId,
            GroupId = g.Group1.Id,
            Title = "Optics Quiz 1 Updated",
            Type = QuizType.Quiz,
            DurationMinutes = 45,
            StartAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddMinutes(-10)),
            EndAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddHours(5)),
            MaxAttempts = 1
        });
        Assert.Equal(FailureKind.Validation, lockedEdit.FailureKind);
    }

    [Fact]
    public async Task TimedQuiz_ReloadResumes_LateAutosaveTriggersAutoSubmitAndObjectiveAutoGrades_BR05_BR06_D19()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var bank = BuildBank(g.Db, t1User);
        var teacherQuizSvc = BuildQuizService(g.Db, t1User, clock);

        var topicId = (await bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Dynamics" })).Data;
        var qMcqId = (await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.MCQ,
            Text = "F = m * ?",
            Points = 4m,
            Options =
            [
                new QuestionOptionFormDto { Text = "a", IsCorrect = true },
                new QuestionOptionFormDto { Text = "v", IsCorrect = false }
            ]
        })).Data;

        var qWrittenId = (await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.Written,
            Text = "State Newton's 2nd law.",
            Points = 6m
        })).Data;

        var quizId = (await teacherQuizSvc.CreateAsync(new QuizFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Dynamics Timed Exam",
            Type = QuizType.Exam,
            DurationMinutes = 20,
            StartAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddMinutes(-5)),
            EndAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddHours(3)),
            MaxAttempts = 1,
            ShuffleQuestions = true,
            ShuffleOptions = true
        })).Data;

        await teacherQuizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = qMcqId });
        await teacherQuizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = qWrittenId });
        await teacherQuizSvc.PublishAsync(quizId);

        // Unenrolled student is Forbidden (BR-04)
        var s3QuizSvc = BuildQuizService(g.Db, MockUser(RoleName.Student, "u-s3", studentId: g.UnenrolledStudent.Id), clock);
        var deniedStart = await s3QuizSvc.StartOrResumeAttemptAsync(quizId);
        Assert.Equal(FailureKind.Forbidden, deniedStart.FailureKind);

        // Student1 starts attempt
        var s1QuizSvc = BuildQuizService(g.Db, MockUser(RoleName.Student, "u-s1", studentId: g.Student1.Id), clock);
        var startRes = await s1QuizSvc.StartOrResumeAttemptAsync(quizId);
        Assert.True(startRes.Succeeded);
        Assert.False(startRes.Data!.IsAlreadyCompleted);
        var attemptId = startRes.Data.AttemptId;

        var take1 = await s1QuizSvc.GetAttemptTakeViewAsync(attemptId);
        Assert.True(take1.Succeeded);
        Assert.Equal(1200, take1.Data!.RemainingSeconds);

        var correctOptionId = await g.Db.QuestionOptions
            .Where(o => o.QuestionId == qMcqId && o.IsCorrect)
            .Select(o => o.Id)
            .FirstAsync();

        // Autosave objective + written answers after 5 minutes
        clock.Advance(TimeSpan.FromMinutes(5));
        var saveMcq = await s1QuizSvc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = attemptId, QuestionId = qMcqId, SelectedOptionId = correctOptionId });
        var saveWritten = await s1QuizSvc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = attemptId, QuestionId = qWrittenId, TextAnswer = "Force equals mass times acceleration." });
        Assert.True(saveMcq.Data!.Saved);
        Assert.True(saveWritten.Data!.Saved);
        Assert.Equal(900, saveWritten.Data.RemainingSeconds);

        // Page reload after another 5 minutes resumes the same InProgress attempt with saved answers & ~600s left
        clock.Advance(TimeSpan.FromMinutes(5));
        var reloadStart = await s1QuizSvc.StartOrResumeAttemptAsync(quizId);
        Assert.Equal(attemptId, reloadStart.Data!.AttemptId);
        Assert.False(reloadStart.Data.IsAlreadyCompleted);
        var reloadTake = await s1QuizSvc.GetAttemptTakeViewAsync(attemptId);
        Assert.Equal(600, reloadTake.Data!.RemainingSeconds);
        Assert.Equal(correctOptionId, reloadTake.Data.Questions.First(q => q.QuestionId == qMcqId).SelectedOptionId);
        Assert.Equal("Force equals mass times acceleration.", reloadTake.Data.Questions.First(q => q.QuestionId == qWrittenId).TextAnswer);

        // Advance past deadline (20m total -> +11m = 21m) and attempt a late autosave -> rejected + AutoSubmitted!
        clock.Advance(TimeSpan.FromMinutes(11));
        var lateSave = await s1QuizSvc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = attemptId, QuestionId = qWrittenId, TextAnswer = "Late edit" });
        Assert.True(lateSave.Succeeded);
        Assert.False(lateSave.Data!.Saved);
        Assert.True(lateSave.Data.Expired);
        Assert.True(lateSave.Data.AlreadySubmitted);

        var result = await s1QuizSvc.GetAttemptResultAsync(attemptId);
        Assert.True(result.Succeeded);
        Assert.Equal(AttemptStatus.AutoSubmitted, result.Data!.Status);
        Assert.Equal(4m, result.Data.TotalScore); // MCQ auto-graded; Written still pending
        Assert.Equal(1, result.Data.PendingWrittenCount);
        Assert.False(result.Data.CanReviewAnswers); // Locked until written graded
    }

    [Fact]
    public async Task ObjectiveOnlyQuiz_AutoGradesToGraded_DoubleSubmitIsIdempotent_AndRowVersionEnforced_BR05_BR06_BR10()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 6, 14, 0, 0, TimeSpan.Zero));
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var bank = BuildBank(g.Db, t1User);
        var teacherQuizSvc = BuildQuizService(g.Db, t1User, clock);

        var topicId = (await bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Waves" })).Data;
        var qTfId = (await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.TrueFalse,
            Text = "Sound requires a medium to propagate.",
            Points = 10m,
            Options =
            [
                new QuestionOptionFormDto { Text = "True", IsCorrect = true },
                new QuestionOptionFormDto { Text = "False", IsCorrect = false }
            ]
        })).Data;

        var quizId = (await teacherQuizSvc.CreateAsync(new QuizFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Waves Quick Check",
            Type = QuizType.Quiz,
            DurationMinutes = 10,
            StartAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddMinutes(-1)),
            EndAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddHours(1)),
            MaxAttempts = 1
        })).Data;

        await teacherQuizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = qTfId });
        await teacherQuizSvc.PublishAsync(quizId);

        var s1QuizSvc = BuildQuizService(g.Db, MockUser(RoleName.Student, "u-s1", studentId: g.Student1.Id), clock);
        var attemptId = (await s1QuizSvc.StartOrResumeAttemptAsync(quizId)).Data!.AttemptId;

        var correctOptId = await g.Db.QuestionOptions.Where(o => o.QuestionId == qTfId && o.IsCorrect).Select(o => o.Id).FirstAsync();
        await s1QuizSvc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = attemptId, QuestionId = qTfId, SelectedOptionId = correctOptId });

        // Simulate RowVersion token on InMemory entity to verify BR-10 conflict guard
        var trackedAttempt = await g.Db.QuizAttempts.FindAsync(attemptId);
        trackedAttempt!.RowVersion = new byte[] { 1, 2, 3, 4 };
        await g.Db.SaveChangesAsync();

        var staleSubmit = await s1QuizSvc.SubmitAttemptAsync(new AttemptSubmitDto
        {
            AttemptId = attemptId,
            IsTimeout = false,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 9, 9, 9, 9 })
        });
        Assert.Equal(FailureKind.Conflict, staleSubmit.FailureKind);

        // Valid submit transitions straight to Graded for objective-only quiz
        var firstSubmit = await s1QuizSvc.SubmitAttemptAsync(new AttemptSubmitDto
        {
            AttemptId = attemptId,
            IsTimeout = false,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 })
        });
        Assert.True(firstSubmit.Succeeded);
        Assert.Equal(AttemptStatus.Graded, firstSubmit.Data!.Status);
        Assert.Equal(10m, firstSubmit.Data.TotalScore);
        Assert.True(firstSubmit.Data.CanReviewAnswers);

        // Double-submit returns the existing Graded result idempotently (BR-05)
        var doubleSubmit = await s1QuizSvc.SubmitAttemptAsync(new AttemptSubmitDto
        {
            AttemptId = attemptId,
            IsTimeout = false,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 1, 2, 3, 4 })
        });
        Assert.True(doubleSubmit.Succeeded);
        Assert.Equal(AttemptStatus.Graded, doubleSubmit.Data!.Status);
        Assert.Equal(10m, doubleSubmit.Data.TotalScore);

        // Parent & Student notified
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-s1" && n.Type == NotificationType.Quiz && n.LinkUrl == $"/Quizzes/Result/{attemptId}"));
        Assert.True(await g.Db.Notifications.AnyAsync(n => n.UserId == "u-p1" && n.Type == NotificationType.Quiz && n.LinkUrl == $"/Quizzes/Result/{attemptId}"));
    }

    [Fact]
    public async Task ManualWrittenGrading_AndExamAnalytics_EnforceConcurrencyAuditAndCalculateHardestQuestions_BR06_BR10_BR16()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.Zero));
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id);
        var bank = BuildBank(g.Db, t1User);
        var tQuizSvc = BuildQuizService(g.Db, t1User, clock);

        var topicId = (await bank.CreateTopicAsync(new TopicFormDto { CourseId = g.Course1.Id, Name = "Thermodynamics" })).Data;
        var qMcqId = (await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.MCQ,
            Text = "Absolute zero in Celsius?",
            Points = 4m,
            Options =
            [
                new QuestionOptionFormDto { Text = "-273.15", IsCorrect = true },
                new QuestionOptionFormDto { Text = "0", IsCorrect = false }
            ]
        })).Data;
        var qWrittenId = (await bank.CreateQuestionAsync(new QuestionFormDto
        {
            TopicId = topicId,
            Type = QuestionType.Written,
            Text = "Define entropy.",
            Points = 6m
        })).Data;

        var quizId = (await tQuizSvc.CreateAsync(new QuizFormDto
        {
            GroupId = g.Group1.Id,
            Title = "Thermo Quiz",
            Type = QuizType.Quiz,
            DurationMinutes = 20,
            StartAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddMinutes(-5)),
            EndAtCairo = CairoTimeConverter.ToCairo(clock.GetUtcNow().UtcDateTime.AddHours(2)),
            MaxAttempts = 1
        })).Data;
        await tQuizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = qMcqId });
        await tQuizSvc.AddQuestionAsync(new QuizQuestionAddDto { QuizId = quizId, QuestionId = qWrittenId });
        await tQuizSvc.PublishAsync(quizId);

        var wrongOpt = await g.Db.QuestionOptions.Where(o => o.QuestionId == qMcqId && !o.IsCorrect).Select(o => o.Id).FirstAsync();
        var rightOpt = await g.Db.QuestionOptions.Where(o => o.QuestionId == qMcqId && o.IsCorrect).Select(o => o.Id).FirstAsync();

        // Student1 answers MCQ right & Written; Student2 answers MCQ wrong & Written
        var s1Svc = BuildQuizService(g.Db, MockUser(RoleName.Student, "u-s1", studentId: g.Student1.Id), clock);
        var att1Id = (await s1Svc.StartOrResumeAttemptAsync(quizId)).Data!.AttemptId;
        await s1Svc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = att1Id, QuestionId = qMcqId, SelectedOptionId = rightOpt });
        await s1Svc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = att1Id, QuestionId = qWrittenId, TextAnswer = "Measure of disorder." });
        await s1Svc.SubmitAttemptAsync(new AttemptSubmitDto { AttemptId = att1Id });

        var s2Svc = BuildQuizService(g.Db, MockUser(RoleName.Student, "u-s2", studentId: g.Student2.Id), clock);
        var att2Id = (await s2Svc.StartOrResumeAttemptAsync(quizId)).Data!.AttemptId;
        await s2Svc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = att2Id, QuestionId = qMcqId, SelectedOptionId = wrongOpt });
        await s2Svc.AutosaveAnswerAsync(new AttemptAutosaveDto { AttemptId = att2Id, QuestionId = qWrittenId, TextAnswer = "Energy lost." });
        await s2Svc.SubmitAttemptAsync(new AttemptSubmitDto { AttemptId = att2Id });

        var tracked1 = await g.Db.QuizAttempts.FindAsync(att1Id);
        tracked1!.RowVersion = new byte[] { 5, 6, 7, 8 };
        await g.Db.SaveChangesAsync();

        var writtenAns1Id = await g.Db.AttemptAnswers.Where(a => a.AttemptId == att1Id && a.QuestionId == qWrittenId).Select(a => a.Id).FirstAsync();
        var writtenAns2Id = await g.Db.AttemptAnswers.Where(a => a.AttemptId == att2Id && a.QuestionId == qWrittenId).Select(a => a.Id).FirstAsync();

        // Stale RowVersion rejected (BR-10)
        var staleGrade = await tQuizSvc.GradeWrittenAnswersAsync(new ManualQuizGradeDto
        {
            AttemptId = att1Id,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 1, 1, 1, 1 }),
            Items = [new WrittenAnswerGradeItemDto { AnswerId = writtenAns1Id, AwardedPoints = 5m }]
        });
        Assert.Equal(FailureKind.Conflict, staleGrade.FailureKind);

        // Out-of-bounds score rejected
        var badGrade = await tQuizSvc.GradeWrittenAnswersAsync(new ManualQuizGradeDto
        {
            AttemptId = att1Id,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 5, 6, 7, 8 }),
            Items = [new WrittenAnswerGradeItemDto { AnswerId = writtenAns1Id, AwardedPoints = 9m }]
        });
        Assert.Equal(FailureKind.Validation, badGrade.FailureKind);

        // Valid grading for Student1 (4 + 5 = 9/10) and Student2 (0 + 2 = 2/10)
        var okGrade1 = await tQuizSvc.GradeWrittenAnswersAsync(new ManualQuizGradeDto
        {
            AttemptId = att1Id,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 5, 6, 7, 8 }),
            Items = [new WrittenAnswerGradeItemDto { AnswerId = writtenAns1Id, AwardedPoints = 5m, Feedback = "Clear!" }]
        });
        Assert.True(okGrade1.Succeeded);

        var okGrade2 = await tQuizSvc.GradeWrittenAnswersAsync(new ManualQuizGradeDto
        {
            AttemptId = att2Id,
            RowVersionBase64 = "",
            Items = [new WrittenAnswerGradeItemDto { AnswerId = writtenAns2Id, AwardedPoints = 2m, Feedback = "Incomplete" }]
        });
        Assert.True(okGrade2.Succeeded);

        Assert.True(await g.Db.AuditLogs.AnyAsync(a => a.EntityName == nameof(QuizAttempt) && a.Action == "QuizAttemptGraded"));

        var analyticsRes = await tQuizSvc.GetAnalyticsAsync(quizId);
        Assert.True(analyticsRes.Succeeded);
        var an = analyticsRes.Data!;
        Assert.Equal(2, an.TotalSubmittedAttempts);
        Assert.Equal(2, an.GradedAttempts);
        Assert.Equal(5.5m, an.AverageScore);
        Assert.Equal(2m, an.MinScore);
        Assert.Equal(9m, an.MaxScore);
        Assert.Equal(2, an.HardestQuestions.Count);
        Assert.Equal(qWrittenId, an.HardestQuestions[0].QuestionId); // 100% < 6pts
        Assert.Equal(100m, an.HardestQuestions[0].ErrorRatePercent);
    }

    [Fact]
    public async Task Gradebook_CombinesAssignmentsQuizzesManualGrades_AndEnforcesOwnershipAndConcurrency_BR04_BR10_BR16()
    {
        var g = await CreateSeededContextAsync();
        await using var _ = g.Db;

        // Seed a graded assignment + graded quiz + manual grade
        var hw = new Assignment { GroupId = g.Group1.Id, Title = "HW 1", DueDate = DateTime.UtcNow.AddDays(-1), MaxScore = 20m };
        g.Db.Assignments.Add(hw);
        await g.Db.SaveChangesAsync();

        g.Db.AssignmentSubmissions.Add(new AssignmentSubmission
        {
            AssignmentId = hw.Id,
            StudentId = g.Student1.Id,
            Status = SubmissionStatus.Graded,
            Score = 18m,
            GradedAt = DateTime.UtcNow
        });

        var quiz = new Quiz { GroupId = g.Group1.Id, Title = "Quiz 1", TotalPoints = 10m, StartAt = DateTime.UtcNow.AddDays(-2), EndAt = DateTime.UtcNow.AddDays(1), Status = QuizStatus.Published };
        g.Db.Quizzes.Add(quiz);
        await g.Db.SaveChangesAsync();

        g.Db.QuizAttempts.Add(new QuizAttempt
        {
            QuizId = quiz.Id,
            StudentId = g.Student1.Id,
            StartedAt = DateTime.UtcNow.AddHours(-2),
            SubmittedAt = DateTime.UtcNow.AddHours(-1),
            Status = AttemptStatus.Graded,
            TotalScore = 8m,
            AttemptNumber = 1
        });
        await g.Db.SaveChangesAsync();

        var t1Gb = BuildGradebook(g.Db, MockUser(RoleName.Teacher, "u-t1", teacherId: g.Teacher1.Id));
        var createManual = await t1Gb.CreateManualGradeAsync(new ManualGradeFormDto
        {
            GroupId = g.Group1.Id,
            StudentId = g.Student1.Id,
            Title = "Lab Oral",
            Score = 14m,
            MaxScore = 20m,
            Notes = "Good lab explanation"
        });
        Assert.True(createManual.Succeeded);
        var manualId = createManual.Data;

        // Check group gradebook aggregation for Student1: (18 + 8 + 14) / (20 + 10 + 20) = 40 / 50 = 80%
        var boardRes = await t1Gb.GetGroupGradebookAsync(g.Group1.Id);
        Assert.True(boardRes.Succeeded);
        var s1Row = boardRes.Data!.Rows.Single(r => r.StudentId == g.Student1.Id);
        Assert.Equal(40m, s1Row.EarnedTotal);
        Assert.Equal(50m, s1Row.PossibleTotal);
        Assert.Equal(80m, s1Row.OverallPercentage);

        // Stale RowVersion on manual grade update rejected (BR-10)
        var trackedGrade = await g.Db.Grades.FindAsync(manualId);
        trackedGrade!.RowVersion = new byte[] { 2, 2, 2, 2 };
        await g.Db.SaveChangesAsync();

        var staleUpd = await t1Gb.UpdateManualGradeAsync(new ManualGradeFormDto
        {
            Id = manualId,
            GroupId = g.Group1.Id,
            StudentId = g.Student1.Id,
            Title = "Lab Oral",
            Score = 16m,
            MaxScore = 20m,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 9, 9, 9, 9 })
        });
        Assert.Equal(FailureKind.Conflict, staleUpd.FailureKind);

        var okUpd = await t1Gb.UpdateManualGradeAsync(new ManualGradeFormDto
        {
            Id = manualId,
            GroupId = g.Group1.Id,
            StudentId = g.Student1.Id,
            Title = "Lab Oral",
            Score = 16m,
            MaxScore = 20m,
            RowVersionBase64 = Convert.ToBase64String(new byte[] { 2, 2, 2, 2 })
        });
        Assert.True(okUpd.Succeeded);
        Assert.True(await g.Db.AuditLogs.AnyAsync(a => a.EntityName == nameof(Grade) && a.Action == "ManualGradeUpdated"));

        // BR-04 / BR-07 ownership checks
        var s1Gb = BuildGradebook(g.Db, MockUser(RoleName.Student, "u-s1", studentId: g.Student1.Id));
        var ownRes = await s1Gb.GetStudentGradebookAsync(null);
        Assert.True(ownRes.Succeeded);
        Assert.Equal(42m, ownRes.Data!.OverallEarned);
        var otherStudentRes = await s1Gb.GetStudentGradebookAsync(g.Student2.Id);
        Assert.Equal(FailureKind.Forbidden, otherStudentRes.FailureKind);

        var p1Gb = BuildGradebook(g.Db, MockUser(RoleName.Parent, "u-p1", parentId: g.Parent1.Id));
        Assert.True((await p1Gb.GetStudentGradebookAsync(g.Student1.Id)).Succeeded);
        Assert.Equal(FailureKind.Forbidden, (await p1Gb.GetStudentGradebookAsync(g.UnenrolledStudent.Id)).FailureKind);

        var astGb = BuildGradebook(g.Db, MockUser(RoleName.Assistant, "u-a1", assistantId: g.Assistant1.Id));
        Assert.Equal(FailureKind.Forbidden, (await astGb.GetGroupGradebookAsync(g.Group1.Id)).FailureKind);
    }
}
