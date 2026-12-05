using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.DAL.Seed;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Development DbSeeder seeding Center(1), 5 roles, demo users,
//              2 AcademicTerms, multiple Parents, good & struggling Students,
//              attendance, assignments, quizzes, subscriptions, and payments.
// Notes:       Demo passwords are for Development demo only (documented in foundation.md).
// ═══════════════════════════════════════════════════════════════════════════
public static class DbSeeder
{
    public const string DemoPassword = "Demo@12345";

    public static async Task SeedAsync(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        // 1. Ensure CenterId = 1 exists
        if (!await db.Centers.AnyAsync())
        {
            db.Centers.Add(new Center
            {
                Name = "السنتر التعليمي الذكي",
                PrimaryColor = "#1D4ED8",
                SecondaryColor = "#0F766E",
                ContactPhone = "+20 100 000 0000",
                ContactEmail = "info@smartcenter.local",
                Address = "القاهرة - مدينة نصر",
                CurrencyLabel = "EGP"
            });
            await db.SaveChangesAsync();
        }

        // 2. Ensure all 5 Roles exist
        foreach (var role in Enum.GetNames<RoleName>())
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 3. Seed demo users (idempotent)
        var adminUser = await EnsureUserAsync(userManager, "admin@smartcenter.local", "مدير السنتر", RoleName.Admin);
        var teacher1User = await EnsureUserAsync(userManager, "teacher1@smartcenter.local", "أ. أحمد محمود", RoleName.Teacher);
        var teacher2User = await EnsureUserAsync(userManager, "teacher2@smartcenter.local", "أ. سارة علي", RoleName.Teacher);
        var assistant1User = await EnsureUserAsync(userManager, "assistant1@smartcenter.local", "يوسف طارق", RoleName.Assistant);
        var parent1User = await EnsureUserAsync(userManager, "parent1@smartcenter.local", "م. خالد حسن", RoleName.Parent);
        var parent2User = await EnsureUserAsync(userManager, "parent2@smartcenter.local", "د. منى إبراهيم", RoleName.Parent);

        var studentUsers = new[]
        {
            await EnsureUserAsync(userManager, "student1@smartcenter.local", "عمر خالد حسن", RoleName.Student),
            await EnsureUserAsync(userManager, "student2@smartcenter.local", "نور خالد حسن", RoleName.Student),
            await EnsureUserAsync(userManager, "student3@smartcenter.local", "كريم إبراهيم", RoleName.Student),
            await EnsureUserAsync(userManager, "student4@smartcenter.local", "ملك إبراهيم", RoleName.Student)
        };

        // 4. Domain profiles & academic data
        if (await db.Teachers.AnyAsync())
        {
            return;
        }

        var t1 = new Teacher { UserId = teacher1User.Id, FullName = teacher1User.FullName, Phone = "01011111111", Specialization = "الرياضيات" };
        var t2 = new Teacher { UserId = teacher2User.Id, FullName = teacher2User.FullName, Phone = "01022222222", Specialization = "الفيزياء" };
        db.Teachers.AddRange(t1, t2);

        var a1 = new Assistant
        {
            UserId = assistant1User.Id,
            FullName = assistant1User.FullName,
            Phone = "01033333333",
            CanTakeAttendance = true,
            CanRecordPayments = true,
            CanViewStudents = true,
            CanManageSchedule = false,
            CanViewReports = false
        };
        db.Assistants.Add(a1);

        var p1 = new Parent { UserId = parent1User.Id, FullName = parent1User.FullName, Phone = "01044444444", Email = parent1User.Email!, Address = "مدينة نصر" };
        var p2 = new Parent { UserId = parent2User.Id, FullName = parent2User.FullName, Phone = "01055555555", Email = parent2User.Email!, Address = "مصر الجديدة" };
        db.Parents.AddRange(p1, p2);

        var students = new[]
        {
            new Student { UserId = studentUsers[0].Id, FullName = studentUsers[0].FullName, Phone = "01111111111", GradeLevel = "الثالث الثانوي", StudentCode = "SC-2026-001" },
            new Student { UserId = studentUsers[1].Id, FullName = studentUsers[1].FullName, Phone = "01111111112", GradeLevel = "الثاني الثانوي", StudentCode = "SC-2026-002" },
            new Student { UserId = studentUsers[2].Id, FullName = studentUsers[2].FullName, Phone = "01111111113", GradeLevel = "الثالث الثانوي", StudentCode = "SC-2026-003" },
            new Student { UserId = studentUsers[3].Id, FullName = studentUsers[3].FullName, Phone = "01111111114", GradeLevel = "الثالث الثانوي", StudentCode = "SC-2026-004" }
        };
        db.Students.AddRange(students);
        await db.SaveChangesAsync();

        db.ParentStudents.AddRange(
            new ParentStudent { ParentId = p1.Id, StudentId = students[0].Id, Relationship = "Father" },
            new ParentStudent { ParentId = p1.Id, StudentId = students[1].Id, Relationship = "Father" },
            new ParentStudent { ParentId = p2.Id, StudentId = students[2].Id, Relationship = "Mother" },
            new ParentStudent { ParentId = p2.Id, StudentId = students[3].Id, Relationship = "Mother" }
        );

        // Two Academic Terms (Part 12 T2.1 #6)
        var now = DateTime.UtcNow;
        var prevTerm = new AcademicTerm
        {
            Name = "الفصل الدراسي الأول",
            AcademicYear = "2025-2026",
            StartDate = now.AddMonths(-6),
            EndDate = now.AddMonths(-2),
            IsCurrent = false
        };
        var currentTerm = new AcademicTerm
        {
            Name = "الفصل الدراسي الثاني",
            AcademicYear = "2025-2026",
            StartDate = now.AddMonths(-1),
            EndDate = now.AddMonths(3),
            IsCurrent = true
        };
        db.AcademicTerms.AddRange(prevTerm, currentTerm);

        var roomA = new Room { Name = "قاعة أ (101)", Capacity = 30 };
        var roomB = new Room { Name = "قاعة ب (102)", Capacity = 25 };
        db.Rooms.AddRange(roomA, roomB);

        var math = new Course { Name = "الرياضيات البحتة", Code = "MATH-3", GradeLevel = "الثالث الثانوي" };
        var physics = new Course { Name = "الفيزياء", Code = "PHYS-3", GradeLevel = "الثالث الثانوي" };
        db.Courses.AddRange(math, physics);
        await db.SaveChangesAsync();

        var gMath = new Group { Name = "مجموعة الرياضيات - السبت والثلاثاء", CourseId = math.Id, TeacherId = t1.Id, Capacity = 25, Level = "3-Sec" };
        var gPhys = new Group { Name = "مجموعة الفيزياء - الأحد والأربعاء", CourseId = physics.Id, TeacherId = t2.Id, Capacity = 25, Level = "3-Sec" };
        db.Groups.AddRange(gMath, gPhys);
        await db.SaveChangesAsync();

        var sch1 = new GroupSchedule { GroupId = gMath.Id, RoomId = roomA.Id, TermId = currentTerm.Id, DayOfWeek = DayOfWeek.Saturday, StartTime = new TimeSpan(16, 0, 0), EndTime = new TimeSpan(18, 0, 0) };
        var sch2 = new GroupSchedule { GroupId = gPhys.Id, RoomId = roomB.Id, TermId = currentTerm.Id, DayOfWeek = DayOfWeek.Sunday, StartTime = new TimeSpan(16, 0, 0), EndTime = new TimeSpan(18, 0, 0) };
        db.GroupSchedules.AddRange(sch1, sch2);
        await db.SaveChangesAsync();

        // Enrollments
        foreach (var s in students)
        {
            db.Enrollments.Add(new Enrollment { GroupId = gMath.Id, StudentId = s.Id, Status = EnrollmentStatus.Active });
        }
        db.Enrollments.Add(new Enrollment { GroupId = gPhys.Id, StudentId = students[0].Id, Status = EnrollmentStatus.Active });
        db.Enrollments.Add(new Enrollment { GroupId = gPhys.Id, StudentId = students[2].Id, Status = EnrollmentStatus.Active });

        // 4 past held sessions for gMath so good vs poor attendance is clear
        var sessions = Enumerable.Range(1, 4).Select(i => new Session
        {
            GroupId = gMath.Id,
            GroupScheduleId = sch1.Id,
            RoomId = roomA.Id,
            StartAtUtc = now.AddDays(-7 * (5 - i)),
            EndAtUtc = now.AddDays(-7 * (5 - i)).AddHours(2),
            Status = SessionStatus.Held
        }).ToList();
        db.Sessions.AddRange(sessions);
        await db.SaveChangesAsync();

        // Student1 = Good standing (all Present); Student3 = Poor standing (mostly Absent)
        foreach (var sess in sessions)
        {
            db.Attendances.Add(new Attendance { SessionId = sess.Id, StudentId = students[0].Id, Status = AttendanceStatus.Present, CheckedInAt = sess.StartAtUtc });
            db.Attendances.Add(new Attendance { SessionId = sess.Id, StudentId = students[1].Id, Status = AttendanceStatus.Present, CheckedInAt = sess.StartAtUtc });
            db.Attendances.Add(new Attendance { SessionId = sess.Id, StudentId = students[2].Id, Status = AttendanceStatus.Absent });
            db.Attendances.Add(new Attendance { SessionId = sess.Id, StudentId = students[3].Id, Status = AttendanceStatus.Late, CheckedInAt = sess.StartAtUtc.AddMinutes(15) });
        }

        // Assignments & Submissions (Student1 submitted high score; Student3 missed)
        var hw1 = new Assignment { GroupId = gMath.Id, Title = "واجب التفاضل 1", DueDate = now.AddDays(-5), MaxScore = 20m };
        db.Assignments.Add(hw1);
        await db.SaveChangesAsync();

        db.AssignmentSubmissions.Add(new AssignmentSubmission
        {
            AssignmentId = hw1.Id,
            StudentId = students[0].Id,
            TextAnswer = "تم الحل بالكامل",
            SubmittedAt = now.AddDays(-6),
            Status = SubmissionStatus.Graded,
            Score = 19m,
            GradedBy = teacher1User.Id,
            GradedAt = now.AddDays(-4)
        });

        // Grades & Quiz Attempts (good vs poor)
        db.Grades.AddRange(
            new Grade { StudentId = students[0].Id, GroupId = gMath.Id, Title = "تقييم شهري 1", Score = 48m, MaxScore = 50m },
            new Grade { StudentId = students[2].Id, GroupId = gMath.Id, Title = "تقييم شهري 1", Score = 18m, MaxScore = 50m }
        );

        var topic = new Topic { Name = "التفاضل والتكامل", CourseId = math.Id };
        db.Topics.Add(topic);
        await db.SaveChangesAsync();

        var q1 = new Question
        {
            TopicId = topic.Id,
            Type = QuestionType.MCQ,
            Text = "مشتقة الدالة س² هي:",
            Difficulty = Difficulty.Easy,
            Points = 5m,
            CreatedByTeacherId = t1.Id
        };
        db.Questions.Add(q1);
        await db.SaveChangesAsync();

        var opt1 = new QuestionOption { QuestionId = q1.Id, Text = "2س", IsCorrect = true, Order = 1 };
        var opt2 = new QuestionOption { QuestionId = q1.Id, Text = "س", IsCorrect = false, Order = 2 };
        db.QuestionOptions.AddRange(opt1, opt2);

        var quiz = new Quiz
        {
            GroupId = gMath.Id,
            Title = "اختبار سريع - التفاضل",
            Type = QuizType.Quiz,
            DurationMinutes = 20,
            TotalPoints = 5m,
            StartAt = now.AddDays(-3),
            EndAt = now.AddDays(7),
            Status = QuizStatus.Published
        };
        db.Quizzes.Add(quiz);
        await db.SaveChangesAsync();

        db.QuizQuestions.Add(new QuizQuestion { QuizId = quiz.Id, QuestionId = q1.Id, Order = 1 });
        db.QuizAttempts.AddRange(
            new QuizAttempt { QuizId = quiz.Id, StudentId = students[0].Id, StartedAt = now.AddDays(-2), SubmittedAt = now.AddDays(-2).AddMinutes(10), Status = AttemptStatus.Graded, TotalScore = 5m, AttemptNumber = 1 },
            new QuizAttempt { QuizId = quiz.Id, StudentId = students[2].Id, StartedAt = now.AddDays(-2), SubmittedAt = now.AddDays(-2).AddMinutes(15), Status = AttemptStatus.Graded, TotalScore = 1m, AttemptNumber = 1 }
        );

        // Finance: Plans, Subscriptions, Installments, Payments (Student1 Paid; Student3 Overdue)
        var monthlyPlan = new SubscriptionPlan { Name = "اشتراك شهري", BillingMode = PlanBillingMode.Monthly, Amount = 400m };
        db.SubscriptionPlans.Add(monthlyPlan);
        await db.SaveChangesAsync();

        var subGood = new Subscription { StudentId = students[0].Id, GroupId = gMath.Id, PlanId = monthlyPlan.Id, NetAmount = 400m, Status = SubscriptionStatus.Paid };
        var subPoor = new Subscription { StudentId = students[2].Id, GroupId = gMath.Id, PlanId = monthlyPlan.Id, NetAmount = 400m, Status = SubscriptionStatus.Overdue };
        db.Subscriptions.AddRange(subGood, subPoor);
        await db.SaveChangesAsync();

        var instGood = new Installment { SubscriptionId = subGood.Id, DueDate = now.AddDays(-10), Amount = 400m, PaidAmount = 400m, Status = InstallmentStatus.Paid };
        var instPoor = new Installment { SubscriptionId = subPoor.Id, DueDate = now.AddDays(-10), Amount = 400m, PaidAmount = 0m, Status = InstallmentStatus.Overdue };
        db.Installments.AddRange(instGood, instPoor);
        await db.SaveChangesAsync();

        db.Payments.Add(new Payment
        {
            SubscriptionId = subGood.Id,
            InstallmentId = instGood.Id,
            Amount = 400m,
            Method = PaymentMethod.Cash,
            ReceiptNumber = "REC-2026-0001",
            Status = PaymentStatus.Completed
        });

        db.RegistrationRequests.Add(new RegistrationRequest
        {
            FullName = "زياد طارق",
            Email = "ziad.applicant@smartcenter.local",
            Phone = "01200000001",
            RequestedRole = RoleName.Student,
            Notes = "أرغب في الالتحاق بمجموعة الرياضيات"
        });

        db.Notifications.Add(new Notification
        {
            UserId = parent2User.Id,
            Title = "تنبيه غياب",
            Message = "تغيب الطالب كريم إبراهيم عن حصة الرياضيات.",
            Type = NotificationType.Absence
        });

        db.AuditLogs.Add(new AuditLog
        {
            UserId = adminUser.Id,
            Action = "SeedInitialized",
            EntityName = "Center",
            EntityId = "1",
            NewValue = "{\"Seeded\":true}"
        });

        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        RoleName role)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing != null)
        {
            return existing;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsActive = true,
            CenterId = 1
        };

        var result = await userManager.CreateAsync(user, DemoPassword);
        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(user, role.ToString());
        }

        return user;
    }
}
