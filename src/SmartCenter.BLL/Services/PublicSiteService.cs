using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: PublicSiteService serving anonymous visitor pages (Home,
//              Courses, Teachers, Schedule, Contact) with zero PII (FR54, NFR3).
// ═══════════════════════════════════════════════════════════════════════════
public class PublicSiteService : IPublicSiteService
{
    private readonly ApplicationDbContext _db;

    public PublicSiteService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<PublicHomeDto> GetHomeAsync(CancellationToken ct = default)
    {
        var center = await GetContactAsync(ct);
        var courses = await GetCoursesAsync(ct);
        var teachersCount = await _db.Teachers.AsNoTracking().CountAsync(t => t.IsActive && !t.IsDeleted, ct);
        var groupsCount = await _db.Groups.AsNoTracking().CountAsync(g => g.IsActive, ct);

        return new PublicHomeDto
        {
            Center = center,
            ActiveCoursesCount = courses.Count,
            ActiveTeachersCount = teachersCount,
            ActiveGroupsCount = groupsCount,
            FeaturedCourses = courses.Take(6).ToList()
        };
    }

    public async Task<IReadOnlyList<PublicCourseCardDto>> GetCoursesAsync(CancellationToken ct = default)
    {
        return await _db.Courses.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new PublicCourseCardDto(
                c.Id,
                c.Name,
                c.Code,
                c.GradeLevel,
                c.Description,
                c.Groups.Count(g => g.IsActive)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PublicTeacherCardDto>> GetTeachersAsync(CancellationToken ct = default)
    {
        return await _db.Teachers.AsNoTracking()
            .Where(t => t.IsActive && !t.IsDeleted)
            .OrderBy(t => t.FullName)
            .Select(t => new PublicTeacherCardDto(
                t.Id,
                t.FullName,
                t.Specialization,
                t.Groups.Count(g => g.IsActive)))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<PublicScheduleRowDto>> GetScheduleAsync(CancellationToken ct = default)
    {
        var rows = await _db.GroupSchedules.AsNoTracking()
            .Where(gs => gs.IsActive && gs.Group.IsActive)
            .Select(gs => new PublicScheduleRowDto(
                gs.Group.Name,
                gs.Group.Course.Name,
                gs.Group.Teacher.FullName,
                gs.Room.Name,
                gs.DayOfWeek,
                gs.StartTime,
                gs.EndTime,
                gs.Group.Level))
            .ToListAsync(ct);

        return rows
            .OrderBy(gs => gs.DayOfWeek)
            .ThenBy(gs => gs.StartTime)
            .ToList();
    }

    public async Task<CenterSettingsDto> GetContactAsync(CancellationToken ct = default)
    {
        var center = await _db.Centers.AsNoTracking().FirstOrDefaultAsync(ct);
        if (center == null)
        {
            return new CenterSettingsDto
            {
                Id = 1,
                Name = "السنتر التعليمي الذكي",
                CurrencyLabel = "EGP"
            };
        }

        return new CenterSettingsDto
        {
            Id = center.Id,
            Name = center.Name,
            LogoPath = center.LogoPath,
            PrimaryColor = center.PrimaryColor,
            SecondaryColor = center.SecondaryColor,
            ContactPhone = center.ContactPhone,
            ContactEmail = center.ContactEmail,
            Address = center.Address,
            CurrencyLabel = center.CurrencyLabel
        };
    }
}
