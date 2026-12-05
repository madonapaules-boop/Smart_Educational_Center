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

public class FoundationTests
{
    private static ApplicationDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task SaveChanges_EnforcesCenterIdOne_OnCenterScopedEntities()
    {
        await using var db = CreateInMemoryDb();
        var room = new Room { Name = "Room 1", Capacity = 20, CenterId = 99 };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();

        Assert.Equal(1, room.CenterId);
    }

    [Fact]
    public async Task OwnershipService_ParentCanOnlyAccessLinkedChildren()
    {
        await using var db = CreateInMemoryDb();
        var s1 = new Student { UserId = "u-s1", FullName = "Child 1", StudentCode = "S1" };
        var s2 = new Student { UserId = "u-s2", FullName = "Other Child", StudentCode = "S2" };
        var p1 = new Parent { UserId = "u-p1", FullName = "Parent 1", Phone = "0100", Email = "p1@test.local" };
        db.Students.AddRange(s1, s2);
        db.Parents.Add(p1);
        await db.SaveChangesAsync();

        db.ParentStudents.Add(new ParentStudent { ParentId = p1.Id, StudentId = s1.Id });
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.ParentId).Returns(p1.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Parent))).Returns(true);

        var service = new OwnershipService(db, currentUser.Object);

        Assert.True(await service.CanAccessStudentAsync(s1.Id));
        Assert.False(await service.CanAccessStudentAsync(s2.Id));
    }

    [Fact]
    public async Task OwnershipService_TeacherCanOnlyAccessOwnGroups()
    {
        await using var db = CreateInMemoryDb();
        var course = new Course { Name = "Math" };
        var t1 = new Teacher { UserId = "u-t1", FullName = "Teacher 1" };
        var t2 = new Teacher { UserId = "u-t2", FullName = "Teacher 2" };
        db.Courses.Add(course);
        db.Teachers.AddRange(t1, t2);
        await db.SaveChangesAsync();

        var g1 = new Group { Name = "G1", CourseId = course.Id, TeacherId = t1.Id, Capacity = 20 };
        var g2 = new Group { Name = "G2", CourseId = course.Id, TeacherId = t2.Id, Capacity = 20 };
        db.Groups.AddRange(g1, g2);
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.TeacherId).Returns(t1.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Teacher))).Returns(true);

        var service = new OwnershipService(db, currentUser.Object);

        Assert.True(await service.CanAccessGroupAsync(g1.Id));
        Assert.False(await service.CanAccessGroupAsync(g2.Id));
    }

    [Fact]
    public async Task OwnershipService_AssistantPermissionsAreEnforced()
    {
        await using var db = CreateInMemoryDb();
        var a1 = new Assistant
        {
            UserId = "u-a1",
            FullName = "Assistant 1",
            CanTakeAttendance = true,
            CanRecordPayments = false
        };
        db.Assistants.Add(a1);
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.IsAuthenticated).Returns(true);
        currentUser.Setup(x => x.AssistantId).Returns(a1.Id);
        currentUser.Setup(x => x.IsInRole(nameof(RoleName.Assistant))).Returns(true);

        var service = new OwnershipService(db, currentUser.Object);

        Assert.True(await service.HasAssistantPermissionAsync("CanTakeAttendance"));
        Assert.False(await service.HasAssistantPermissionAsync("CanRecordPayments"));
    }

    [Fact]
    public async Task AuditAndNotification_StageWithoutSaving_UntilCallerSaves()
    {
        await using var db = CreateInMemoryDb();
        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.UserId).Returns("admin-1");

        var audit = new AuditService(db, currentUser.Object);
        var notify = new NotificationService(db);

        audit.Stage("TestAction", "Student", "1");
        notify.StageInApp("u-1", "Hello", "Message", NotificationType.System);

        Assert.Equal(0, await db.AuditLogs.CountAsync());
        Assert.Equal(0, await db.Notifications.CountAsync());

        await db.SaveChangesAsync();

        Assert.Equal(1, await db.AuditLogs.CountAsync());
        Assert.Equal(1, await db.Notifications.CountAsync());
    }

    [Fact]
    public async Task AiServiceStub_LogsRequestInLocalMode()
    {
        await using var db = CreateInMemoryDb();
        var stub = new AiServiceStub(db, Options.Create(new AiOptions()), NullLogger<AiServiceStub>.Instance);

        var res = await stub.ComputeRiskAsync(1);

        Assert.Equal(AiMode.Local, res.Mode);
        Assert.Null(res.Score);
        Assert.Equal(1, await db.AiRequestLogs.CountAsync());
    }

    [Fact]
    public async Task CenterSettingsService_UpdatesSettingsAndLogsAudit()
    {
        await using var db = CreateInMemoryDb();
        db.Centers.Add(new Center { Name = "Old Name", CurrencyLabel = "EGP" });
        await db.SaveChangesAsync();

        var currentUser = new Mock<ICurrentUserService>();
        currentUser.Setup(x => x.UserId).Returns("admin-1");
        var audit = new AuditService(db, currentUser.Object);
        var service = new CenterSettingsService(db, audit);

        var result = await service.UpdateSettingsAsync(new CenterSettingsDto
        {
            Name = "New Center",
            CurrencyLabel = "EGP",
            PrimaryColor = "#111827"
        });

        Assert.True(result.Succeeded);
        var updated = await db.Centers.FirstAsync();
        Assert.Equal("New Center", updated.Name);
        Assert.Equal(1, await db.AuditLogs.CountAsync());
    }
}
