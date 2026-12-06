using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class AcademicTermService : IAcademicTermService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public AcademicTermService(ApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<AcademicTermDto>> GetPagedAsync(string? search, int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var (page, size) = PagedResult<AcademicTermDto>.Normalize(pageNumber, pageSize);
        var query = _db.AcademicTerms.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.AcademicYear.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.IsCurrent)
            .ThenByDescending(t => t.StartDate)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(t => new AcademicTermDto(
                t.Id,
                t.Name,
                t.AcademicYear,
                t.StartDate,
                t.EndDate,
                t.IsCurrent,
                t.GroupSchedules.Count(gs => gs.IsActive)))
            .ToListAsync(ct);

        return new PagedResult<AcademicTermDto> { Items = items, PageNumber = page, PageSize = size, TotalCount = total };
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetTermOptionsAsync(CancellationToken ct = default)
    {
        return await _db.AcademicTerms.AsNoTracking()
            .OrderByDescending(t => t.IsCurrent)
            .ThenByDescending(t => t.StartDate)
            .Select(t => new LookupOptionDto(t.Id, $"{t.Name} ({t.AcademicYear})"))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<AcademicTermFormDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var term = await _db.AcademicTerms.AsNoTracking()
            .Where(t => t.Id == id)
            .Select(t => new AcademicTermFormDto
            {
                Id = t.Id,
                Name = t.Name,
                AcademicYear = t.AcademicYear,
                StartDate = t.StartDate,
                EndDate = t.EndDate,
                IsCurrent = t.IsCurrent
            })
            .FirstOrDefaultAsync(ct);

        return term == null ? ServiceResult<AcademicTermFormDto>.NotFound() : ServiceResult<AcademicTermFormDto>.Success(term);
    }

    public async Task<ServiceResult<int>> CreateAsync(AcademicTermFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.AcademicYear))
            return ServiceResult<int>.Validation("Term name and academic year are required.");

        if (dto.EndDate.Date <= dto.StartDate.Date)
            return ServiceResult<int>.Validation("End date must be after start date.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        if (dto.IsCurrent)
        {
            await ClearCurrentFlagAsync(null, ct);
        }

        var term = new AcademicTerm
        {
            Name = dto.Name.Trim(),
            AcademicYear = dto.AcademicYear.Trim(),
            StartDate = DateTime.SpecifyKind(dto.StartDate.Date, DateTimeKind.Utc),
            EndDate = DateTime.SpecifyKind(dto.EndDate.Date, DateTimeKind.Utc),
            IsCurrent = dto.IsCurrent
        };

        _db.AcademicTerms.Add(term);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("AcademicTermCreated", nameof(AcademicTerm), term.Id.ToString(), null, dto);
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(term.Id);
    }

    public async Task<ServiceResult> UpdateAsync(AcademicTermFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.AcademicYear))
            return ServiceResult.Validation("Term name and academic year are required.");

        if (dto.EndDate.Date <= dto.StartDate.Date)
            return ServiceResult.Validation("End date must be after start date.");

        var term = await _db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == dto.Id, ct);
        if (term == null)
            return ServiceResult.NotFound("Academic term not found.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        if (dto.IsCurrent)
        {
            await ClearCurrentFlagAsync(term.Id, ct);
        }

        var oldVal = new { term.Name, term.AcademicYear, term.StartDate, term.EndDate, term.IsCurrent };
        term.Name = dto.Name.Trim();
        term.AcademicYear = dto.AcademicYear.Trim();
        term.StartDate = DateTime.SpecifyKind(dto.StartDate.Date, DateTimeKind.Utc);
        term.EndDate = DateTime.SpecifyKind(dto.EndDate.Date, DateTimeKind.Utc);
        term.IsCurrent = dto.IsCurrent;

        _audit.Stage("AcademicTermUpdated", nameof(AcademicTerm), term.Id.ToString(), oldVal, dto);
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> SetCurrentAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var term = await _db.AcademicTerms.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (term == null)
            return ServiceResult.NotFound("Academic term not found.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);
        await ClearCurrentFlagAsync(id, ct);
        term.IsCurrent = true;
        _audit.Stage("AcademicTermSetCurrent", nameof(AcademicTerm), id.ToString());
        await _db.SaveChangesAsync(ct);
        if (tx != null) await tx.CommitAsync(ct);

        return ServiceResult.Success();
    }

    private async Task ClearCurrentFlagAsync(int? exceptId, CancellationToken ct)
    {
        var currentTerms = await _db.AcademicTerms
            .Where(t => t.IsCurrent && (!exceptId.HasValue || t.Id != exceptId.Value))
            .ToListAsync(ct);
        foreach (var t in currentTerms)
        {
            t.IsCurrent = false;
        }
    }
}

public class CourseService : ICourseService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public CourseService(ApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<CourseDto>> GetPagedAsync(
        string? search,
        string? gradeLevel,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<CourseDto>.Normalize(pageNumber, pageSize);
        var query = _db.Courses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(gradeLevel))
        {
            var gl = gradeLevel.Trim();
            query = query.Where(c => c.GradeLevel == gl);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(c => c.Name.Contains(term) || (c.Code != null && c.Code.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(c => new CourseDto(c.Id, c.Name, c.Code, c.Description, c.GradeLevel, c.Groups.Count))
            .ToListAsync(ct);

        return new PagedResult<CourseDto> { Items = items, PageNumber = page, PageSize = size, TotalCount = total };
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetCourseOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Courses.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new LookupOptionDto(
                c.Id,
                string.IsNullOrWhiteSpace(c.Code) ? c.Name : $"{c.Name} ({c.Code})"))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<CourseFormDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var course = await _db.Courses.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CourseFormDto
            {
                Id = c.Id,
                Name = c.Name,
                Code = c.Code,
                Description = c.Description,
                GradeLevel = c.GradeLevel
            })
            .FirstOrDefaultAsync(ct);

        return course == null ? ServiceResult<CourseFormDto>.NotFound() : ServiceResult<CourseFormDto>.Success(course);
    }

    public async Task<ServiceResult<int>> CreateAsync(CourseFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult<int>.Validation("Course name is required.");

        var course = new Course
        {
            Name = dto.Name.Trim(),
            Code = string.IsNullOrWhiteSpace(dto.Code) ? null : dto.Code.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            GradeLevel = string.IsNullOrWhiteSpace(dto.GradeLevel) ? null : dto.GradeLevel.Trim()
        };

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("CourseCreated", nameof(Course), course.Id.ToString(), null, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(course.Id);
    }

    public async Task<ServiceResult> UpdateAsync(CourseFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult.Validation("Course name is required.");

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == dto.Id, ct);
        if (course == null)
            return ServiceResult.NotFound("Course not found.");

        var oldVal = new { course.Name, course.Code, course.Description, course.GradeLevel };
        course.Name = dto.Name.Trim();
        course.Code = string.IsNullOrWhiteSpace(dto.Code) ? null : dto.Code.Trim();
        course.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        course.GradeLevel = string.IsNullOrWhiteSpace(dto.GradeLevel) ? null : dto.GradeLevel.Trim();

        _audit.Stage("CourseUpdated", nameof(Course), course.Id.ToString(), oldVal, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (course == null)
            return ServiceResult.NotFound("Course not found.");

        var hasGroups = await _db.Groups.AsNoTracking().AnyAsync(g => g.CourseId == id, ct);
        var hasTopics = await _db.Topics.AsNoTracking().AnyAsync(t => t.CourseId == id, ct);
        if (hasGroups || hasTopics)
            return ServiceResult.Validation("Cannot delete a course that has groups or topics.");

        _db.Courses.Remove(course);
        _audit.Stage("CourseDeleted", nameof(Course), id.ToString(), new { course.Name }, null);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}

public class RoomService : IRoomService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public RoomService(ApplicationDbContext db, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<RoomDto>> GetPagedAsync(
        string? search,
        bool? isActive,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<RoomDto>.Normalize(pageNumber, pageSize);
        var query = _db.Rooms.AsNoTracking();

        if (isActive.HasValue)
            query = query.Where(r => r.IsActive == isActive.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(r => r.Name.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(r => r.Name)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(r => new RoomDto(r.Id, r.Name, r.Capacity, r.IsActive))
            .ToListAsync(ct);

        return new PagedResult<RoomDto> { Items = items, PageNumber = page, PageSize = size, TotalCount = total };
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetActiveRoomOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Rooms.AsNoTracking()
            .Where(r => r.IsActive)
            .OrderBy(r => r.Name)
            .Select(r => new LookupOptionDto(r.Id, $"{r.Name} ({r.Capacity})"))
            .ToListAsync(ct);
    }

    public async Task<ServiceResult<RoomFormDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        var room = await _db.Rooms.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RoomFormDto { Id = r.Id, Name = r.Name, Capacity = r.Capacity, IsActive = r.IsActive })
            .FirstOrDefaultAsync(ct);

        return room == null ? ServiceResult<RoomFormDto>.NotFound() : ServiceResult<RoomFormDto>.Success(room);
    }

    public async Task<ServiceResult<int>> CreateAsync(RoomFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult<int>.Validation("Room name is required.");

        if (dto.Capacity <= 0)
            return ServiceResult<int>.Validation("Room capacity must be greater than zero.");

        var room = new Room
        {
            Name = dto.Name.Trim(),
            Capacity = dto.Capacity,
            IsActive = dto.IsActive
        };

        _db.Rooms.Add(room);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("RoomCreated", nameof(Room), room.Id.ToString(), null, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(room.Id);
    }

    public async Task<ServiceResult> UpdateAsync(RoomFormDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.Name))
            return ServiceResult.Validation("Room name is required.");

        if (dto.Capacity <= 0)
            return ServiceResult.Validation("Room capacity must be greater than zero.");

        var room = await _db.Rooms.FirstOrDefaultAsync(r => r.Id == dto.Id, ct);
        if (room == null)
            return ServiceResult.NotFound("Room not found.");

        var oldVal = new { room.Name, room.Capacity, room.IsActive };
        room.Name = dto.Name.Trim();
        room.Capacity = dto.Capacity;
        room.IsActive = dto.IsActive;

        _audit.Stage("RoomUpdated", nameof(Room), room.Id.ToString(), oldVal, dto);
        await _db.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}
