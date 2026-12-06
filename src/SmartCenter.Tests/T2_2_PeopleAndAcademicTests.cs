using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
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

public class T2_2_PeopleAndAcademicTests
{
    private static async Task<(ApplicationDbContext Db, UserManager<ApplicationUser> UserManager)> CreateTestContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        var db = new ApplicationDbContext(options);

        var userStore = new UserStore<ApplicationUser, IdentityRole, ApplicationDbContext>(db);
        var userManager = new UserManager<ApplicationUser>(
            userStore,
            Options.Create(new IdentityOptions
            {
                User = { RequireUniqueEmail = true },
                Password = { RequiredLength = 6, RequireNonAlphanumeric = false, RequireUppercase = false, RequireLowercase = false, RequireDigit = false }
            }),
            new PasswordHasher<ApplicationUser>(),
            new[] { new UserValidator<ApplicationUser>() },
            new[] { new PasswordValidator<ApplicationUser>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);

        var roleStore = new RoleStore<IdentityRole, ApplicationDbContext>(db);
        var roleManager = new RoleManager<IdentityRole>(
            roleStore,
            new[] { new RoleValidator<IdentityRole>() },
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            NullLogger<RoleManager<IdentityRole>>.Instance);

        foreach (var role in Enum.GetNames<RoleName>())
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        db.Centers.Add(new Center { Name = "Smart Center Test" });
        await db.SaveChangesAsync();

        return (db, userManager);
    }

    private static Mock<ICurrentUserService> MockUser(
        RoleName role,
        string userId = "user-1",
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
    public async Task Acceptance_FullTermCanBeSetUpFromEmpty_WithZeroCalendarConflicts()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var ownership = new OwnershipService(db, admin);
        var conflictChecker = new ConflictChecker(db);

        var termSvc = new AcademicTermService(db, admin, audit);
        var courseSvc = new CourseService(db, admin, audit);
        var roomSvc = new RoomService(db, admin, audit);
        var teacherSvc = new TeacherService(db, userManager, admin, audit);
        var studentSvc = new StudentService(db, userManager, ownership, admin, audit);
        var parentSvc = new ParentService(db, userManager, admin, audit);
        var groupSvc = new GroupService(db, admin, ownership, conflictChecker, notify, audit);
        var calendarSvc = new CalendarService(db, admin, ownership);

        // 1. Setup Term, Rooms, Courses, Teachers
        var termStart = new DateTime(2026, 9, 5); // Saturday
        var termEnd = new DateTime(2026, 9, 25);  // 3 weeks
        var termRes = await termSvc.CreateAsync(new AcademicTermFormDto
        {
            Name = "Fall 2026",
            AcademicYear = "2026-2027",
            StartDate = termStart,
            EndDate = termEnd,
            IsCurrent = true
        });
        Assert.True(termRes.Succeeded);

        var room1Res = await roomSvc.CreateAsync(new RoomFormDto { Name = "Room A", Capacity = 30, IsActive = true });
        var room2Res = await roomSvc.CreateAsync(new RoomFormDto { Name = "Room B", Capacity = 25, IsActive = true });
        Assert.True(room1Res.Succeeded);
        Assert.True(room2Res.Succeeded);

        var mathRes = await courseSvc.CreateAsync(new CourseFormDto { Name = "Mathematics", Code = "MATH-101" });
        var physRes = await courseSvc.CreateAsync(new CourseFormDto { Name = "Physics", Code = "PHYS-101" });
        Assert.True(mathRes.Succeeded);
        Assert.True(physRes.Succeeded);

        var t1Res = await teacherSvc.CreateAsync(new TeacherCreateDto { FullName = "Mr. Tarek", Email = "tarek@sc.local", Password = "Password123" });
        var t2Res = await teacherSvc.CreateAsync(new TeacherCreateDto { FullName = "Ms. Nadia", Email = "nadia@sc.local", Password = "Password123" });
        Assert.True(t1Res.Succeeded);
        Assert.True(t2Res.Succeeded);

        // 2. Create Groups & Weekly Schedules (automatic session generation)
        var g1Res = await groupSvc.CreateAsync(new GroupFormDto { Name = "Math Sat", CourseId = mathRes.Data, TeacherId = t1Res.Data, Capacity = 20 });
        var g2Res = await groupSvc.CreateAsync(new GroupFormDto { Name = "Phys Sun", CourseId = physRes.Data, TeacherId = t2Res.Data, Capacity = 20 });
        Assert.True(g1Res.Succeeded);
        Assert.True(g2Res.Succeeded);

        var sch1 = await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g1Res.Data,
            RoomId = room1Res.Data,
            TermId = termRes.Data,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(18, 0, 0)
        });
        var sch2 = await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g2Res.Data,
            RoomId = room2Res.Data,
            TermId = termRes.Data,
            DayOfWeek = DayOfWeek.Sunday,
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(18, 0, 0)
        });
        Assert.True(sch1.Succeeded);
        Assert.Equal(3, sch1.Data!.GeneratedSessionsCount); // Sep 5, Sep 12, Sep 19
        Assert.True(sch2.Succeeded);
        Assert.Equal(3, sch2.Data!.GeneratedSessionsCount); // Sep 6, Sep 13, Sep 20

        // 3. Create Student, Parent, link Parent-Student, Enroll student in both non-conflicting groups
        var sRes = await studentSvc.CreateAsync(new StudentCreateDto { FullName = "Ali Hassan", Email = "ali@sc.local", Password = "Password123" });
        var pRes = await parentSvc.CreateAsync(new ParentCreateDto { FullName = "Hassan Father", Email = "hassan@sc.local", Phone = "01012345678", Password = "Password123" });
        Assert.True(sRes.Succeeded);
        Assert.True(pRes.Succeeded);
        Assert.True((await parentSvc.LinkStudentAsync(pRes.Data, sRes.Data, "Father")).Succeeded);

        Assert.True((await groupSvc.EnrollStudentAsync(g1Res.Data, sRes.Data)).Data!.Enrolled);
        Assert.True((await groupSvc.EnrollStudentAsync(g2Res.Data, sRes.Data)).Data!.Enrolled);

        // 4. Verify Weekly Calendar shows generated sessions and ZERO conflicts
        var calRes = await calendarSvc.GetWeeklyCalendarAsync(new DateTime(2026, 9, 5), null, null, null, null);
        Assert.True(calRes.Succeeded);
        Assert.Equal(2, calRes.Data!.Sessions.Count);
        Assert.False(calRes.Data.HasAnyConflicts);
        Assert.Empty(calRes.Data.DetectedConflicts);
    }

    [Fact]
    public async Task BR01_CapacityWaitlistPromotionAndTransfer_EnforcedCorrectly()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var ownership = new OwnershipService(db, admin);
        var conflictChecker = new ConflictChecker(db);

        var courseSvc = new CourseService(db, admin, audit);
        var teacherSvc = new TeacherService(db, userManager, admin, audit);
        var studentSvc = new StudentService(db, userManager, ownership, admin, audit);
        var groupSvc = new GroupService(db, admin, ownership, conflictChecker, notify, audit);

        var cId = (await courseSvc.CreateAsync(new CourseFormDto { Name = "English" })).Data;
        var tId = (await teacherSvc.CreateAsync(new TeacherCreateDto { FullName = "Teacher E", Email = "te@sc.local", Password = "Password123" })).Data;

        // Group A has capacity = 1; Group B has capacity = 2
        var gA = (await groupSvc.CreateAsync(new GroupFormDto { Name = "Group A", CourseId = cId, TeacherId = tId, Capacity = 1 })).Data;
        var gB = (await groupSvc.CreateAsync(new GroupFormDto { Name = "Group B", CourseId = cId, TeacherId = tId, Capacity = 2 })).Data;

        var s1 = (await studentSvc.CreateAsync(new StudentCreateDto { FullName = "Student 1", Email = "s1@sc.local", Password = "Password123" })).Data;
        var s2 = (await studentSvc.CreateAsync(new StudentCreateDto { FullName = "Student 2", Email = "s2@sc.local", Password = "Password123" })).Data;

        // Enroll s1 -> Active
        var e1 = await groupSvc.EnrollStudentAsync(gA, s1);
        Assert.True(e1.Succeeded);
        Assert.True(e1.Data!.Enrolled);

        // Enroll s2 -> Full, goes to Waitlist Position 1 (BR-01)
        var e2 = await groupSvc.EnrollStudentAsync(gA, s2);
        Assert.True(e2.Succeeded);
        Assert.False(e2.Data!.Enrolled);
        Assert.True(e2.Data.Waitlisted);
        Assert.Equal(1, e2.Data.WaitlistPosition);

        // Transfer s1 from Group A to Group B -> s1 Transferred + Active in B, and s2 auto-promoted in Group A!
        var enrollment1 = await db.Enrollments.FirstAsync(e => e.GroupId == gA && e.StudentId == s1);
        var transferRes = await groupSvc.TransferStudentAsync(enrollment1.Id, gB);
        Assert.True(transferRes.Succeeded);
        Assert.Equal(s2, transferRes.Data);

        Assert.Equal(EnrollmentStatus.Transferred, (await db.Enrollments.FindAsync(enrollment1.Id))!.Status);
        Assert.True(await db.Enrollments.AnyAsync(e => e.GroupId == gB && e.StudentId == s1 && e.Status == EnrollmentStatus.Active));
        Assert.True(await db.Enrollments.AnyAsync(e => e.GroupId == gA && e.StudentId == s2 && e.Status == EnrollmentStatus.Active));
        Assert.Equal(WaitlistStatus.Promoted, (await db.WaitlistEntries.FirstAsync(w => w.GroupId == gA && w.StudentId == s2)).Status);
    }

    [Fact]
    public async Task BR02_ConflictChecker_DetectsTeacherRoomAndStudentOverlaps_AndIgnoresCancelled()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var ownership = new OwnershipService(db, admin);
        var conflictChecker = new ConflictChecker(db);

        var termSvc = new AcademicTermService(db, admin, audit);
        var courseSvc = new CourseService(db, admin, audit);
        var roomSvc = new RoomService(db, admin, audit);
        var teacherSvc = new TeacherService(db, userManager, admin, audit);
        var studentSvc = new StudentService(db, userManager, ownership, admin, audit);
        var groupSvc = new GroupService(db, admin, ownership, conflictChecker, notify, audit);
        var sessionSvc = new SessionService(db, admin, ownership, conflictChecker, notify, audit);

        var termId = (await termSvc.CreateAsync(new AcademicTermFormDto
        {
            Name = "Term 1",
            AcademicYear = "2026",
            StartDate = new DateTime(2026, 10, 3), // Sat
            EndDate = new DateTime(2026, 10, 17),
            IsCurrent = true
        })).Data;
        var r1 = (await roomSvc.CreateAsync(new RoomFormDto { Name = "Room 1", Capacity = 20 })).Data;
        var r2 = (await roomSvc.CreateAsync(new RoomFormDto { Name = "Room 2", Capacity = 20 })).Data;
        var cId = (await courseSvc.CreateAsync(new CourseFormDto { Name = "Science" })).Data;
        var t1 = (await teacherSvc.CreateAsync(new TeacherCreateDto { FullName = "Teacher 1", Email = "t1@sc.local", Password = "Password123" })).Data;
        var t2 = (await teacherSvc.CreateAsync(new TeacherCreateDto { FullName = "Teacher 2", Email = "t2@sc.local", Password = "Password123" })).Data;

        var g1 = (await groupSvc.CreateAsync(new GroupFormDto { Name = "G1", CourseId = cId, TeacherId = t1, Capacity = 10 })).Data;
        var g2SameTeacher = (await groupSvc.CreateAsync(new GroupFormDto { Name = "G2-SameTeacher", CourseId = cId, TeacherId = t1, Capacity = 10 })).Data;
        var g3DiffTeacher = (await groupSvc.CreateAsync(new GroupFormDto { Name = "G3-DiffTeacher", CourseId = cId, TeacherId = t2, Capacity = 10 })).Data;

        // Schedule G1: Saturday 16:00-18:00 in Room 1 with Teacher 1
        Assert.True((await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g1,
            RoomId = r1,
            TermId = termId,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(18, 0, 0)
        })).Succeeded);

        // 1. Teacher conflict: G2 (same Teacher 1) in Room 2 on Sat 17:00-19:00 -> BLOCKED
        var teacherOverlap = await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g2SameTeacher,
            RoomId = r2,
            TermId = termId,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(17, 0, 0),
            EndTime = new TimeSpan(19, 0, 0)
        });
        Assert.False(teacherOverlap.Succeeded);

        // 2. Room conflict: G3 (different Teacher 2) in Room 1 on Sat 15:30-16:30 -> BLOCKED
        var roomOverlap = await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g3DiffTeacher,
            RoomId = r1,
            TermId = termId,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(15, 30, 0),
            EndTime = new TimeSpan(16, 30, 0)
        });
        Assert.False(roomOverlap.Succeeded);

        // Schedule G3 in Room 2 at same time (valid: different teacher + different room)
        Assert.True((await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = g3DiffTeacher,
            RoomId = r2,
            TermId = termId,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(18, 0, 0)
        })).Succeeded);

        // 3. Student conflict: enroll student in G1, then attempt to enroll same student in G3 (overlapping time) -> BLOCKED
        var s1 = (await studentSvc.CreateAsync(new StudentCreateDto { FullName = "Student Overlap", Email = "so@sc.local", Password = "Password123" })).Data;
        Assert.True((await groupSvc.EnrollStudentAsync(g1, s1)).Succeeded);
        var studentOverlap = await groupSvc.EnrollStudentAsync(g3DiffTeacher, s1);
        Assert.False(studentOverlap.Succeeded);

        // 4. Cancelled session does not conflict when rescheduling G3 session into Room 1 at a cancelled slot
        var g1Session = await db.Sessions.FirstAsync(s => s.GroupId == g1);
        var g3Session = await db.Sessions.FirstAsync(s => s.GroupId == g3DiffTeacher && s.StartAtUtc == g1Session.StartAtUtc);
        Assert.True((await sessionSvc.CancelAsync(g1Session.Id, "Cancelled for test")).Succeeded);

        var resched = await sessionSvc.RescheduleAsync(new SessionRescheduleDto
        {
            SessionId = g3Session.Id,
            RoomId = r1,
            CairoDate = CairoTimeConverter.ToCairo(g1Session.StartAtUtc).Date,
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(18, 0, 0),
            Notes = "Moved to Room 1"
        });
        Assert.True(resched.Succeeded);
    }

    [Fact]
    public async Task BR04_RoleScopedIsolation_ForStudentParentTeacherAndAssistant()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var conflictChecker = new ConflictChecker(db);

        var termId = (await new AcademicTermService(db, admin, audit).CreateAsync(new AcademicTermFormDto
        {
            Name = "T",
            AcademicYear = "2026",
            StartDate = new DateTime(2026, 9, 5),
            EndDate = new DateTime(2026, 9, 12),
            IsCurrent = true
        })).Data;
        var rId = (await new RoomService(db, admin, audit).CreateAsync(new RoomFormDto { Name = "R", Capacity = 20 })).Data;
        var cId = (await new CourseService(db, admin, audit).CreateAsync(new CourseFormDto { Name = "Chem" })).Data;
        var t1 = (await new TeacherService(db, userManager, admin, audit).CreateAsync(new TeacherCreateDto { FullName = "T1", Email = "t1@sc.local", Password = "Password123" })).Data;
        var t2 = (await new TeacherService(db, userManager, admin, audit).CreateAsync(new TeacherCreateDto { FullName = "T2", Email = "t2@sc.local", Password = "Password123" })).Data;

        var adminOwnership = new OwnershipService(db, admin);
        var adminGroupSvc = new GroupService(db, admin, adminOwnership, conflictChecker, notify, audit);
        var adminStudentSvc = new StudentService(db, userManager, adminOwnership, admin, audit);
        var adminParentSvc = new ParentService(db, userManager, admin, audit);

        var g1 = (await adminGroupSvc.CreateAsync(new GroupFormDto { Name = "G1-T1", CourseId = cId, TeacherId = t1, Capacity = 10 })).Data;
        var g2 = (await adminGroupSvc.CreateAsync(new GroupFormDto { Name = "G2-T2", CourseId = cId, TeacherId = t2, Capacity = 10 })).Data;

        await adminGroupSvc.AddScheduleAsync(new GroupScheduleCreateDto { GroupId = g1, RoomId = rId, TermId = termId, DayOfWeek = DayOfWeek.Saturday, StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(12, 0, 0) });
        await adminGroupSvc.AddScheduleAsync(new GroupScheduleCreateDto { GroupId = g2, RoomId = rId, TermId = termId, DayOfWeek = DayOfWeek.Sunday, StartTime = new TimeSpan(10, 0, 0), EndTime = new TimeSpan(12, 0, 0) });

        var s1 = (await adminStudentSvc.CreateAsync(new StudentCreateDto { FullName = "S1", Email = "s1@sc.local", Password = "Password123" })).Data;
        var s2 = (await adminStudentSvc.CreateAsync(new StudentCreateDto { FullName = "S2", Email = "s2@sc.local", Password = "Password123" })).Data;
        var p1 = (await adminParentSvc.CreateAsync(new ParentCreateDto { FullName = "P1", Email = "p1@sc.local", Phone = "0101", Password = "Password123" })).Data;

        await adminParentSvc.LinkStudentAsync(p1, s1, "Father");
        await adminGroupSvc.EnrollStudentAsync(g1, s1);
        await adminGroupSvc.EnrollStudentAsync(g2, s2);

        // Student s1 cannot access s2 or g2; calendar shows only g1
        var s1User = MockUser(RoleName.Student, "u-s1", studentId: s1).Object;
        var s1Ownership = new OwnershipService(db, s1User);
        var s1StudentSvc = new StudentService(db, userManager, s1Ownership, s1User, audit);
        var s1CalendarSvc = new CalendarService(db, s1User, s1Ownership);

        Assert.Equal(FailureKind.Forbidden, (await s1StudentSvc.GetByIdAsync(s2)).FailureKind);
        Assert.Equal(FailureKind.Forbidden, (await s1StudentSvc.GetQrCardAsync(s2)).FailureKind);
        Assert.True((await s1StudentSvc.GetQrCardAsync(s1)).Succeeded);

        var s1Cal = await s1CalendarSvc.GetWeeklyCalendarAsync(new DateTime(2026, 9, 5), null, null, null, null);
        Assert.Single(s1Cal.Data!.Sessions);
        Assert.Equal(g1, s1Cal.Data.Sessions[0].GroupId);

        // Parent p1 can access s1, NOT s2; calendar shows only s1's group
        var p1User = MockUser(RoleName.Parent, "u-p1", parentId: p1).Object;
        var p1Ownership = new OwnershipService(db, p1User);
        var p1StudentSvc = new StudentService(db, userManager, p1Ownership, p1User, audit);
        var p1CalendarSvc = new CalendarService(db, p1User, p1Ownership);

        Assert.True((await p1StudentSvc.GetByIdAsync(s1)).Succeeded);
        Assert.Equal(FailureKind.Forbidden, (await p1StudentSvc.GetByIdAsync(s2)).FailureKind);
        var p1Cal = await p1CalendarSvc.GetWeeklyCalendarAsync(new DateTime(2026, 9, 5), null, null, null, null);
        Assert.Single(p1Cal.Data!.Sessions);
        Assert.Equal(g1, p1Cal.Data.Sessions[0].GroupId);

        // Teacher t1 sees only g1, forbidden on g2
        var t1User = MockUser(RoleName.Teacher, "u-t1", teacherId: t1).Object;
        var t1Ownership = new OwnershipService(db, t1User);
        var t1GroupSvc = new GroupService(db, t1User, t1Ownership, conflictChecker, notify, audit);
        Assert.True((await t1GroupSvc.GetByIdAsync(g1)).Succeeded);
        Assert.Equal(FailureKind.Forbidden, (await t1GroupSvc.GetByIdAsync(g2)).FailureKind);
    }

    [Fact]
    public async Task Sessions_CancelRescheduleMakeup_CallINotificationService()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notifyMock = new Mock<INotificationService>();
        var ownership = new OwnershipService(db, admin);
        var conflictChecker = new ConflictChecker(db);

        var termId = (await new AcademicTermService(db, admin, audit).CreateAsync(new AcademicTermFormDto
        {
            Name = "Term",
            AcademicYear = "2026",
            StartDate = new DateTime(2026, 11, 7),
            EndDate = new DateTime(2026, 11, 14),
            IsCurrent = true
        })).Data;
        var rId = (await new RoomService(db, admin, audit).CreateAsync(new RoomFormDto { Name = "Room N", Capacity = 20 })).Data;
        var cId = (await new CourseService(db, admin, audit).CreateAsync(new CourseFormDto { Name = "Bio" })).Data;
        var tId = (await new TeacherService(db, userManager, admin, audit).CreateAsync(new TeacherCreateDto { FullName = "Dr. Samy", Email = "samy@sc.local", Password = "Password123" })).Data;
        var sId = (await new StudentService(db, userManager, ownership, admin, audit).CreateAsync(new StudentCreateDto { FullName = "Salma", Email = "salma@sc.local", Password = "Password123" })).Data;
        var pId = (await new ParentService(db, userManager, admin, audit).CreateAsync(new ParentCreateDto { FullName = "Salma Parent", Email = "sp@sc.local", Phone = "0102", Password = "Password123" })).Data;

        await new ParentService(db, userManager, admin, audit).LinkStudentAsync(pId, sId, "Mother");

        var groupSvc = new GroupService(db, admin, ownership, conflictChecker, notifyMock.Object, audit);
        var gId = (await groupSvc.CreateAsync(new GroupFormDto { Name = "Bio Sat", CourseId = cId, TeacherId = tId, Capacity = 10 })).Data;
        await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto { GroupId = gId, RoomId = rId, TermId = termId, DayOfWeek = DayOfWeek.Saturday, StartTime = new TimeSpan(14, 0, 0), EndTime = new TimeSpan(16, 0, 0) });
        await groupSvc.EnrollStudentAsync(gId, sId);

        notifyMock.Invocations.Clear();

        var sessionSvc = new SessionService(db, admin, ownership, conflictChecker, notifyMock.Object, audit);
        var sessions = await db.Sessions.OrderBy(s => s.StartAtUtc).ToListAsync();
        Assert.Equal(2, sessions.Count);

        // Reschedule session[0] -> notifies student, parent, and teacher (3 recipients)
        var resched = await sessionSvc.RescheduleAsync(new SessionRescheduleDto
        {
            SessionId = sessions[0].Id,
            RoomId = rId,
            CairoDate = new DateTime(2026, 11, 8),
            StartTime = new TimeSpan(15, 0, 0),
            EndTime = new TimeSpan(17, 0, 0)
        });
        Assert.True(resched.Succeeded);
        notifyMock.Verify(n => n.StageInApp(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), NotificationType.SessionChange, It.IsAny<string>()), Times.Exactly(3));

        // Cancel + Makeup on session[1] -> notifies 3 recipients
        notifyMock.Invocations.Clear();
        var makeup = await sessionSvc.CreateMakeupAsync(new SessionMakeupDto
        {
            GroupId = gId,
            RoomId = rId,
            OriginalSessionId = sessions[1].Id,
            CancelOriginalSession = true,
            CairoDate = new DateTime(2026, 11, 16),
            StartTime = new TimeSpan(18, 0, 0),
            EndTime = new TimeSpan(20, 0, 0)
        });
        Assert.True(makeup.Succeeded);
        Assert.Equal(SessionStatus.Cancelled, (await db.Sessions.FindAsync(sessions[1].Id))!.Status);
        Assert.True((await db.Sessions.FindAsync(makeup.Data))!.IsMakeup);
        notifyMock.Verify(n => n.StageInApp(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), NotificationType.SessionChange, It.IsAny<string>()), Times.Exactly(3));
    }

    [Fact]
    public async Task Students_QrCardAndExcelImport_WorkEndToEnd()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var ownership = new OwnershipService(db, admin);
        var studentSvc = new StudentService(db, userManager, ownership, admin, audit);

        // Build Excel workbook with 2 valid rows and 1 invalid row
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Students");
        ws.Cell(1, 1).Value = "FullName";
        ws.Cell(1, 2).Value = "Email";
        ws.Cell(1, 3).Value = "Phone";
        ws.Cell(1, 4).Value = "GradeLevel";
        ws.Cell(1, 5).Value = "StudentCode";
        ws.Cell(1, 6).Value = "Password";

        ws.Cell(2, 1).Value = "Youssef Adel";
        ws.Cell(2, 2).Value = "youssef@sc.local";
        ws.Cell(2, 3).Value = "01099999991";
        ws.Cell(2, 4).Value = "3-Sec";

        ws.Cell(3, 1).Value = "Invalid Email Student";
        ws.Cell(3, 2).Value = "not-an-email";

        ws.Cell(4, 1).Value = "Mariam Nabil";
        ws.Cell(4, 2).Value = "mariam@sc.local";
        ws.Cell(4, 3).Value = "01099999992";
        ws.Cell(4, 4).Value = "2-Sec";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;

        var importRes = await studentSvc.ImportFromExcelAsync(ms);
        Assert.True(importRes.Succeeded);
        Assert.Equal(3, importRes.Data!.TotalRows);
        Assert.Equal(2, importRes.Data.ImportedCount);
        Assert.Equal(1, importRes.Data.SkippedCount);
        Assert.Single(importRes.Data.RowErrors);

        var importedStudent = await db.Students.FirstAsync(s => s.FullName == "Youssef Adel");
        var qrRes = await studentSvc.GetQrCardAsync(importedStudent.Id);
        Assert.True(qrRes.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(qrRes.Data!.QrPngBase64));

        var png = studentSvc.GenerateQrCodePng(importedStudent.QrToken);
        Assert.True(png.Length > 100);
        // PNG magic bytes: 89 50 4E 47
        Assert.Equal(0x89, png[0]);
        Assert.Equal(0x50, png[1]);
        Assert.Equal(0x4E, png[2]);
        Assert.Equal(0x47, png[3]);
    }

    [Fact]
    public async Task BR14_AssistantPermissions_EnforcedOnScheduleAndStudentAccess()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var conflictChecker = new ConflictChecker(db);

        var assistantSvc = new AssistantService(db, userManager, admin, audit);
        var restrictedId = (await assistantSvc.CreateAsync(new AssistantCreateDto
        {
            FullName = "Restricted Assistant",
            Email = "ast1@sc.local",
            Password = "Password123",
            CanViewStudents = false,
            CanManageSchedule = false
        })).Data;
        var allowedId = (await assistantSvc.CreateAsync(new AssistantCreateDto
        {
            FullName = "Schedule Assistant",
            Email = "ast2@sc.local",
            Password = "Password123",
            CanViewStudents = true,
            CanManageSchedule = true
        })).Data;

        var cId = (await new CourseService(db, admin, audit).CreateAsync(new CourseFormDto { Name = "Arabic" })).Data;
        var tId = (await new TeacherService(db, userManager, admin, audit).CreateAsync(new TeacherCreateDto { FullName = "Mr. Amr", Email = "amr@sc.local", Password = "Password123" })).Data;
        var adminOwnership = new OwnershipService(db, admin);
        await new StudentService(db, userManager, adminOwnership, admin, audit).CreateAsync(new StudentCreateDto { FullName = "Hana", Email = "hana@sc.local", Password = "Password123" });

        // Restricted assistant
        var astRestricted = MockUser(RoleName.Assistant, "u-ast1", assistantId: restrictedId).Object;
        var astRestrictedOwnership = new OwnershipService(db, astRestricted);
        var astRestrictedGroupSvc = new GroupService(db, astRestricted, astRestrictedOwnership, conflictChecker, notify, audit);
        var astRestrictedStudentSvc = new StudentService(db, userManager, astRestrictedOwnership, astRestricted, audit);

        var createGroupFail = await astRestrictedGroupSvc.CreateAsync(new GroupFormDto { Name = "G-Denied", CourseId = cId, TeacherId = tId, Capacity = 10 });
        Assert.Equal(FailureKind.Forbidden, createGroupFail.FailureKind);
        Assert.Empty((await astRestrictedStudentSvc.GetPagedAsync(null, null, false, 1, 10)).Items);

        // Allowed assistant
        var astAllowed = MockUser(RoleName.Assistant, "u-ast2", assistantId: allowedId).Object;
        var astAllowedOwnership = new OwnershipService(db, astAllowed);
        var astAllowedGroupSvc = new GroupService(db, astAllowed, astAllowedOwnership, conflictChecker, notify, audit);
        var astAllowedStudentSvc = new StudentService(db, userManager, astAllowedOwnership, astAllowed, audit);

        var createGroupOk = await astAllowedGroupSvc.CreateAsync(new GroupFormDto { Name = "G-Allowed", CourseId = cId, TeacherId = tId, Capacity = 10 });
        Assert.True(createGroupOk.Succeeded);
        Assert.Single((await astAllowedStudentSvc.GetPagedAsync(null, null, false, 1, 10)).Items);
    }

    [Fact]
    public async Task Sessions_MakeupConflictDetection_BlocksOverlappingRoomAndTeacher()
    {
        var (db, userManager) = await CreateTestContextAsync();
        await using var _ = db;

        var admin = MockUser(RoleName.Admin, "admin-1").Object;
        var audit = new AuditService(db, admin);
        var notify = new NotificationService(db);
        var ownership = new OwnershipService(db, admin);
        var conflictChecker = new ConflictChecker(db);

        var termId = (await new AcademicTermService(db, admin, audit).CreateAsync(new AcademicTermFormDto
        {
            Name = "Term M",
            AcademicYear = "2026",
            StartDate = new DateTime(2026, 12, 5),
            EndDate = new DateTime(2026, 12, 12),
            IsCurrent = true
        })).Data;
        var r1 = (await new RoomService(db, admin, audit).CreateAsync(new RoomFormDto { Name = "R1", Capacity = 20 })).Data;
        var cId = (await new CourseService(db, admin, audit).CreateAsync(new CourseFormDto { Name = "History" })).Data;
        var t1 = (await new TeacherService(db, userManager, admin, audit).CreateAsync(new TeacherCreateDto { FullName = "T-Hist", Email = "th@sc.local", Password = "Password123" })).Data;

        var groupSvc = new GroupService(db, admin, ownership, conflictChecker, notify, audit);
        var gId = (await groupSvc.CreateAsync(new GroupFormDto { Name = "History Sat", CourseId = cId, TeacherId = t1, Capacity = 15 })).Data;
        await groupSvc.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = gId,
            RoomId = r1,
            TermId = termId,
            DayOfWeek = DayOfWeek.Saturday,
            StartTime = new TimeSpan(12, 0, 0),
            EndTime = new TimeSpan(14, 0, 0)
        });

        var sessionSvc = new SessionService(db, admin, ownership, conflictChecker, notify, audit);
        var conflictMakeup = await sessionSvc.CreateMakeupAsync(new SessionMakeupDto
        {
            GroupId = gId,
            RoomId = r1,
            CairoDate = new DateTime(2026, 12, 5),
            StartTime = new TimeSpan(13, 0, 0),
            EndTime = new TimeSpan(15, 0, 0),
            CancelOriginalSession = false
        });

        Assert.False(conflictMakeup.Succeeded);
        Assert.Equal(FailureKind.Validation, conflictMakeup.FailureKind);
    }
}
