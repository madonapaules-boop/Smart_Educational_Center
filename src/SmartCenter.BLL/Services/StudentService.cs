using System.ComponentModel.DataAnnotations;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

public class StudentService : IStudentService
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IOwnershipService _ownership;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public StudentService(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IOwnershipService ownership,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _ownership = ownership;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<PagedResult<StudentListItemDto>> GetPagedAsync(
        string? search,
        string? gradeLevel,
        bool includeDeleted,
        int pageNumber,
        int pageSize,
        CancellationToken ct = default)
    {
        var (page, size) = PagedResult<StudentListItemDto>.Normalize(pageNumber, pageSize);

        var query = _db.Students.AsNoTracking().AsQueryable();

        if (!_currentUser.IsAuthenticated)
        {
            return EmptyPage(page, size);
        }

        if (_currentUser.IsInRole(nameof(RoleName.Admin)))
        {
            if (!includeDeleted)
            {
                query = query.Where(s => !s.IsDeleted);
            }
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Assistant)))
        {
            if (!await _ownership.HasAssistantPermissionAsync("CanViewStudents", ct))
            {
                return EmptyPage(page, size);
            }
            query = query.Where(s => !s.IsDeleted);
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Teacher)) && _currentUser.TeacherId.HasValue)
        {
            var teacherId = _currentUser.TeacherId.Value;
            query = query.Where(s => !s.IsDeleted && s.Enrollments.Any(e =>
                e.Status == EnrollmentStatus.Active && e.Group.TeacherId == teacherId));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Parent)) && _currentUser.ParentId.HasValue)
        {
            var parentId = _currentUser.ParentId.Value;
            query = query.Where(s => !s.IsDeleted && s.ParentLinks.Any(ps => ps.ParentId == parentId));
        }
        else if (_currentUser.IsInRole(nameof(RoleName.Student)) && _currentUser.StudentId.HasValue)
        {
            var studentId = _currentUser.StudentId.Value;
            query = query.Where(s => !s.IsDeleted && s.Id == studentId);
        }
        else
        {
            return EmptyPage(page, size);
        }

        if (!string.IsNullOrWhiteSpace(gradeLevel))
        {
            var gl = gradeLevel.Trim();
            query = query.Where(s => s.GradeLevel == gl);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(s =>
                s.FullName.Contains(term)
                || s.StudentCode.Contains(term)
                || (s.Phone != null && s.Phone.Contains(term))
                || (s.User.Email != null && s.User.Email.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(s => new StudentListItemDto(
                s.Id,
                s.UserId,
                s.FullName,
                s.User.Email ?? string.Empty,
                s.Phone,
                s.GradeLevel,
                s.StudentCode,
                s.PhotoPath,
                s.User.IsActive,
                s.IsDeleted,
                s.Enrollments.Count(e => e.Status == EnrollmentStatus.Active),
                s.ParentLinks.Count))
            .ToListAsync(ct);

        return new PagedResult<StudentListItemDto>
        {
            Items = items,
            PageNumber = page,
            PageSize = size,
            TotalCount = total
        };
    }

    public async Task<ServiceResult<StudentDetailDto>> GetByIdAsync(int id, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessStudentAsync(id, ct))
            return ServiceResult<StudentDetailDto>.Forbidden();

        var student = await _db.Students.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new StudentDetailDto
            {
                Id = s.Id,
                UserId = s.UserId,
                FullName = s.FullName,
                Email = s.User.Email ?? string.Empty,
                Phone = s.Phone,
                GradeLevel = s.GradeLevel,
                StudentCode = s.StudentCode,
                QrToken = s.QrToken,
                PhotoPath = s.PhotoPath,
                IsActive = s.User.IsActive,
                IsDeleted = s.IsDeleted,
                CreatedAt = s.CreatedAt,
                Parents = s.ParentLinks.Select(pl => new StudentParentLinkDto(
                    pl.ParentId,
                    pl.Parent.FullName,
                    pl.Parent.Phone,
                    pl.Parent.Email,
                    pl.Relationship)).ToList(),
                Enrollments = s.Enrollments
                    .OrderByDescending(e => e.EnrolledAt)
                    .Select(e => new StudentEnrollmentSummaryDto(
                        e.Id,
                        e.GroupId,
                        e.Group.Name,
                        e.Group.Course.Name,
                        e.Group.Teacher.FullName,
                        e.Status,
                        e.EnrolledAt)).ToList()
            })
            .FirstOrDefaultAsync(ct);

        return student == null
            ? ServiceResult<StudentDetailDto>.NotFound("Student not found.")
            : ServiceResult<StudentDetailDto>.Success(student);
    }

    public async Task<ServiceResult<StudentQrCardDto>> GetQrCardAsync(int studentId, CancellationToken ct = default)
    {
        if (!await _ownership.CanAccessStudentAsync(studentId, ct))
            return ServiceResult<StudentQrCardDto>.Forbidden();

        var student = await _db.Students.AsNoTracking()
            .Where(s => s.Id == studentId && !s.IsDeleted)
            .Select(s => new
            {
                s.Id,
                s.FullName,
                s.StudentCode,
                s.GradeLevel,
                s.PhotoPath,
                s.QrToken
            })
            .FirstOrDefaultAsync(ct);

        if (student == null)
            return ServiceResult<StudentQrCardDto>.NotFound("Student not found.");

        var centerName = await _db.Centers.AsNoTracking()
            .Select(c => c.Name)
            .FirstOrDefaultAsync(ct) ?? "Smart Educational Center";

        var pngBytes = GenerateQrCodePng(student.QrToken);

        return ServiceResult<StudentQrCardDto>.Success(new StudentQrCardDto
        {
            StudentId = student.Id,
            FullName = student.FullName,
            StudentCode = student.StudentCode,
            GradeLevel = student.GradeLevel,
            PhotoPath = student.PhotoPath,
            QrToken = student.QrToken,
            QrPngBase64 = Convert.ToBase64String(pngBytes),
            CenterName = centerName
        });
    }

    public async Task<ServiceResult<StudentQrCardDto>> GetMyQrCardAsync(CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.StudentId.HasValue)
            return ServiceResult<StudentQrCardDto>.Forbidden();

        return await GetQrCardAsync(_currentUser.StudentId.Value, ct);
    }

    public async Task<ServiceResult<int>> CreateAsync(StudentCreateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<int>.Forbidden();

        var code = await ResolveUniqueStudentCodeAsync(dto.StudentCode, null, ct);
        if (code == null)
            return ServiceResult<int>.Validation($"Student code '{dto.StudentCode}' is already in use.");

        await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

        var userRes = await IdentityUserCreationHelper.CreateUserWithRoleAsync(
            _userManager, dto.FullName, dto.Email, dto.Phone, dto.Password, RoleName.Student);

        if (!userRes.Succeeded || userRes.Data == null)
            return ServiceResult<int>.Validation(userRes.ErrorMessage ?? "Unable to create student user.");

        var student = new Student
        {
            UserId = userRes.Data.Id,
            FullName = dto.FullName.Trim(),
            Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim(),
            GradeLevel = string.IsNullOrWhiteSpace(dto.GradeLevel) ? null : dto.GradeLevel.Trim(),
            StudentCode = code,
            PhotoPath = dto.PhotoPath,
            QrToken = Guid.NewGuid().ToString("N")
        };

        _db.Students.Add(student);
        await _db.SaveChangesAsync(ct);

        _audit.Stage("StudentCreated", nameof(Student), student.Id.ToString(), null,
            new { student.FullName, student.StudentCode, dto.Email });
        await _db.SaveChangesAsync(ct);

        if (tx != null) await tx.CommitAsync(ct);
        return ServiceResult<int>.Success(student.Id);
    }

    public async Task<ServiceResult> UpdateAsync(StudentUpdateDto dto, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        if (string.IsNullOrWhiteSpace(dto.FullName))
            return ServiceResult.Validation("Full name is required.");

        var student = await _db.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == dto.Id, ct);

        if (student == null)
            return ServiceResult.NotFound("Student not found.");

        var code = await ResolveUniqueStudentCodeAsync(dto.StudentCode, student.Id, ct);
        if (code == null)
            return ServiceResult.Validation($"Student code '{dto.StudentCode}' is already in use.");

        var oldState = new { student.FullName, student.Phone, student.GradeLevel, student.StudentCode };

        student.FullName = dto.FullName.Trim();
        student.Phone = string.IsNullOrWhiteSpace(dto.Phone) ? null : dto.Phone.Trim();
        student.GradeLevel = string.IsNullOrWhiteSpace(dto.GradeLevel) ? null : dto.GradeLevel.Trim();
        student.StudentCode = code;
        if (!string.IsNullOrWhiteSpace(dto.PhotoPath))
        {
            student.PhotoPath = dto.PhotoPath;
        }

        student.User.FullName = student.FullName;
        student.User.PhoneNumber = student.Phone;

        _audit.Stage("StudentUpdated", nameof(Student), student.Id.ToString(), oldState,
            new { student.FullName, student.Phone, student.GradeLevel, student.StudentCode });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> SoftDeleteAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var student = await _db.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        if (student == null)
            return ServiceResult.NotFound("Student not found.");

        if (student.IsDeleted)
            return ServiceResult.Validation("Student is already deleted.");

        var now = DateTime.UtcNow;
        student.IsDeleted = true;
        student.DeletedAt = now;
        student.User.IsDeleted = true;
        student.User.DeletedAt = now;
        student.User.IsActive = false;

        _audit.Stage("StudentSoftDeleted", nameof(Student), student.Id.ToString(),
            new { IsDeleted = false }, new { IsDeleted = true, DeletedAt = now });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public async Task<ServiceResult> RestoreAsync(int id, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult.Forbidden();

        var student = await _db.Students
            .Include(s => s.User)
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        if (student == null)
            return ServiceResult.NotFound("Student not found.");

        if (!student.IsDeleted)
            return ServiceResult.Validation("Student is not deleted.");

        student.IsDeleted = false;
        student.DeletedAt = null;
        student.User.IsDeleted = false;
        student.User.DeletedAt = null;
        student.User.IsActive = true;

        _audit.Stage("StudentRestored", nameof(Student), student.Id.ToString(),
            new { IsDeleted = true }, new { IsDeleted = false });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }

    public byte[] GenerateQrCodePng(string qrToken)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(qrToken, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        return png.GetGraphic(10);
    }

    public byte[] GenerateImportTemplateExcel()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Students");
        sheet.Cell(1, 1).Value = "FullName";
        sheet.Cell(1, 2).Value = "Email";
        sheet.Cell(1, 3).Value = "Phone";
        sheet.Cell(1, 4).Value = "GradeLevel";
        sheet.Cell(1, 5).Value = "StudentCode";
        sheet.Cell(1, 6).Value = "Password";

        sheet.Row(1).Style.Font.Bold = true;

        sheet.Cell(2, 1).Value = "أحمد محمد علي";
        sheet.Cell(2, 2).Value = "student.sample@smartcenter.local";
        sheet.Cell(2, 3).Value = "01000000000";
        sheet.Cell(2, 4).Value = "الثالث الثانوي";
        sheet.Cell(2, 5).Value = "";
        sheet.Cell(2, 6).Value = "Demo@12345";

        sheet.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<ServiceResult<StudentImportResultDto>> ImportFromExcelAsync(
        Stream xlsxStream,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<StudentImportResultDto>.Forbidden();

        if (xlsxStream == null || !xlsxStream.CanRead)
            return ServiceResult<StudentImportResultDto>.Validation("Uploaded Excel stream is unreadable.");

        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(xlsxStream);
        }
        catch (Exception)
        {
            return ServiceResult<StudentImportResultDto>.Validation("Invalid .xlsx file format.");
        }

        using (workbook)
        {
            var sheet = workbook.Worksheets.FirstOrDefault();
            if (sheet == null)
                return ServiceResult<StudentImportResultDto>.Validation("Workbook contains no worksheets.");

            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < 2)
                return ServiceResult<StudentImportResultDto>.Validation("No student data rows found below the header row.");

            var existingEmails = new HashSet<string>(
                await _db.Users.AsNoTracking()
                    .Where(u => u.Email != null)
                    .Select(u => u.Email!.ToLower())
                    .ToListAsync(ct),
                StringComparer.OrdinalIgnoreCase);

            var existingCodes = new HashSet<string>(
                await _db.Students.AsNoTracking()
                    .Select(s => s.StudentCode)
                    .ToListAsync(ct),
                StringComparer.OrdinalIgnoreCase);

            var errors = new List<StudentImportRowErrorDto>();
            var imported = 0;
            var totalDataRows = 0;
            var nextSeq = await _db.Students.CountAsync(ct) + 1;

            await using var tx = await TransactionHelper.BeginIfRelationalAsync(_db, ct);

            for (var row = 2; row <= lastRow; row++)
            {
                var fullName = sheet.Cell(row, 1).GetString().Trim();
                var email = sheet.Cell(row, 2).GetString().Trim().ToLowerInvariant();
                var phone = sheet.Cell(row, 3).GetString().Trim();
                var gradeLevel = sheet.Cell(row, 4).GetString().Trim();
                var studentCode = sheet.Cell(row, 5).GetString().Trim();
                var password = sheet.Cell(row, 6).GetString().Trim();

                if (string.IsNullOrWhiteSpace(fullName)
                    && string.IsNullOrWhiteSpace(email)
                    && string.IsNullOrWhiteSpace(phone))
                {
                    continue;
                }

                totalDataRows++;

                if (string.IsNullOrWhiteSpace(fullName))
                {
                    errors.Add(new StudentImportRowErrorDto(row, email, "FullName is required."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(email) || !EmailValidator.IsValid(email))
                {
                    errors.Add(new StudentImportRowErrorDto(row, fullName, "Valid Email is required."));
                    continue;
                }

                if (existingEmails.Contains(email))
                {
                    errors.Add(new StudentImportRowErrorDto(row, email, "Email already exists."));
                    continue;
                }

                if (string.IsNullOrWhiteSpace(studentCode))
                {
                    do
                    {
                        studentCode = $"SC-{DateTime.UtcNow:yyyy}-{nextSeq:D4}";
                        nextSeq++;
                    } while (existingCodes.Contains(studentCode));
                }
                else if (existingCodes.Contains(studentCode))
                {
                    errors.Add(new StudentImportRowErrorDto(row, studentCode, "StudentCode already exists."));
                    continue;
                }

                var userRes = await IdentityUserCreationHelper.CreateUserWithRoleAsync(
                    _userManager, fullName, email, phone, password, RoleName.Student);

                if (!userRes.Succeeded || userRes.Data == null)
                {
                    errors.Add(new StudentImportRowErrorDto(row, email, userRes.ErrorMessage ?? "User creation failed."));
                    continue;
                }

                existingEmails.Add(email);
                existingCodes.Add(studentCode);

                _db.Students.Add(new Student
                {
                    UserId = userRes.Data.Id,
                    FullName = fullName,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
                    GradeLevel = string.IsNullOrWhiteSpace(gradeLevel) ? null : gradeLevel,
                    StudentCode = studentCode,
                    QrToken = Guid.NewGuid().ToString("N")
                });
                imported++;
            }

            if (imported > 0)
            {
                _audit.Stage("StudentsBulkImported", nameof(Student), "Bulk", null,
                    new { Imported = imported, Skipped = errors.Count });
                await _db.SaveChangesAsync(ct);
            }

            if (tx != null) await tx.CommitAsync(ct);

            return ServiceResult<StudentImportResultDto>.Success(new StudentImportResultDto
            {
                TotalRows = totalDataRows,
                ImportedCount = imported,
                SkippedCount = errors.Count,
                RowErrors = errors
            });
        }
    }

    public async Task<IReadOnlyList<LookupOptionDto>> GetActiveStudentOptionsAsync(CancellationToken ct = default)
    {
        return await _db.Students.AsNoTracking()
            .Where(s => !s.IsDeleted)
            .OrderBy(s => s.FullName)
            .Select(s => new LookupOptionDto(s.Id, $"{s.FullName} ({s.StudentCode})"))
            .ToListAsync(ct);
    }

    private async Task<string?> ResolveUniqueStudentCodeAsync(string? requestedCode, int? excludeStudentId, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(requestedCode))
        {
            var trimmed = requestedCode.Trim();
            var exists = await _db.Students.AsNoTracking()
                .AnyAsync(s => s.StudentCode == trimmed && (!excludeStudentId.HasValue || s.Id != excludeStudentId.Value), ct);
            return exists ? null : trimmed;
        }

        var count = await _db.Students.CountAsync(ct) + 1;
        string candidate;
        do
        {
            candidate = $"SC-{DateTime.UtcNow:yyyy}-{count:D4}";
            count++;
        } while (await _db.Students.AsNoTracking().AnyAsync(s => s.StudentCode == candidate, ct));

        return candidate;
    }

    private static PagedResult<StudentListItemDto> EmptyPage(int page, int size) =>
        new() { Items = Array.Empty<StudentListItemDto>(), PageNumber = page, PageSize = size, TotalCount = 0 };
}
