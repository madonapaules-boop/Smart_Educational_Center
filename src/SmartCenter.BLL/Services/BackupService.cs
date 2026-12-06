using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: BackupService exporting a shared-hosting JSON-ZIP archive of all
//              domain tables (excluding secrets/password hashes) and writing an
//              AuditLog record (FR52, UC-20, Part 5.7, NFR5).
// ═══════════════════════════════════════════════════════════════════════════
public class BackupService : IBackupService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public BackupService(
        ApplicationDbContext db,
        ICurrentUserService currentUser,
        IAuditService audit)
    {
        _db = db;
        _currentUser = currentUser;
        _audit = audit;
    }

    public async Task<ServiceResult<BackupExportResultDto>> ExportDatabaseBackupAsync(
        string? ipAddress = null,
        CancellationToken ct = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.IsInRole(nameof(RoleName.Admin)))
            return ServiceResult<BackupExportResultDto>.Forbidden();

        var nowUtc = DateTime.UtcNow;
        var cairoNow = CairoTimeConverter.ToCairo(nowUtc);
        var fileName = $"SmartCenter-Backup-{cairoNow:yyyyMMdd-HHmmss}.zip";

        var tablesCount = 0;
        var totalRows = 0;

        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            async Task WriteTableAsync<T>(string tableName, IQueryable<T> query)
            {
                var rows = await query.ToListAsync(ct);
                tablesCount++;
                totalRows += rows.Count;

                var entry = archive.CreateEntry($"{tableName}.json", CompressionLevel.Optimal);
                await using var entryStream = entry.Open();
                await JsonSerializer.SerializeAsync(entryStream, rows, JsonOptions, ct);
            }

            // Export domain tables without secrets, connection strings, PasswordHash, or SecurityStamp (UC-20)
            await WriteTableAsync("Centers", _db.Centers.AsNoTracking());
            await WriteTableAsync("UsersSanitized", _db.Users.AsNoTracking().Select(u => new
            {
                u.Id,
                u.FullName,
                u.Email,
                u.PhoneNumber,
                u.CenterId,
                u.IsActive,
                u.IsDeleted,
                u.DeletedAt,
                u.CreatedAt
            }));
            await WriteTableAsync("Students", _db.Students.AsNoTracking());
            await WriteTableAsync("Parents", _db.Parents.AsNoTracking());
            await WriteTableAsync("ParentStudents", _db.ParentStudents.AsNoTracking());
            await WriteTableAsync("Teachers", _db.Teachers.AsNoTracking());
            await WriteTableAsync("Assistants", _db.Assistants.AsNoTracking());
            await WriteTableAsync("RegistrationRequests", _db.RegistrationRequests.AsNoTracking());

            await WriteTableAsync("AcademicTerms", _db.AcademicTerms.AsNoTracking());
            await WriteTableAsync("Courses", _db.Courses.AsNoTracking());
            await WriteTableAsync("Rooms", _db.Rooms.AsNoTracking());
            await WriteTableAsync("Groups", _db.Groups.AsNoTracking());
            await WriteTableAsync("GroupSchedules", _db.GroupSchedules.AsNoTracking());
            await WriteTableAsync("Sessions", _db.Sessions.AsNoTracking());
            await WriteTableAsync("Enrollments", _db.Enrollments.AsNoTracking());
            await WriteTableAsync("WaitlistEntries", _db.WaitlistEntries.AsNoTracking());
            await WriteTableAsync("Attendances", _db.Attendances.AsNoTracking());

            await WriteTableAsync("Lectures", _db.Lectures.AsNoTracking());
            await WriteTableAsync("Assignments", _db.Assignments.AsNoTracking());
            await WriteTableAsync("AssignmentSubmissions", _db.AssignmentSubmissions.AsNoTracking());
            await WriteTableAsync("Topics", _db.Topics.AsNoTracking());
            await WriteTableAsync("Questions", _db.Questions.AsNoTracking());
            await WriteTableAsync("QuestionOptions", _db.QuestionOptions.AsNoTracking());
            await WriteTableAsync("Quizzes", _db.Quizzes.AsNoTracking());
            await WriteTableAsync("QuizQuestions", _db.QuizQuestions.AsNoTracking());
            await WriteTableAsync("QuizAttempts", _db.QuizAttempts.AsNoTracking());
            await WriteTableAsync("AttemptAnswers", _db.AttemptAnswers.AsNoTracking());
            await WriteTableAsync("Grades", _db.Grades.AsNoTracking());

            await WriteTableAsync("SubscriptionPlans", _db.SubscriptionPlans.AsNoTracking());
            await WriteTableAsync("Subscriptions", _db.Subscriptions.AsNoTracking());
            await WriteTableAsync("Installments", _db.Installments.AsNoTracking());
            await WriteTableAsync("Payments", _db.Payments.AsNoTracking());
            await WriteTableAsync("Expenses", _db.Expenses.AsNoTracking());
            await WriteTableAsync("TeacherPayRules", _db.TeacherPayRules.AsNoTracking());

            await WriteTableAsync("Notifications", _db.Notifications.AsNoTracking());
            await WriteTableAsync("Announcements", _db.Announcements.AsNoTracking());
            await WriteTableAsync("StudentFeedbacks", _db.StudentFeedbacks.AsNoTracking());
            await WriteTableAsync("StudentRiskSnapshots", _db.StudentRiskSnapshots.AsNoTracking());
            await WriteTableAsync("AiRequestLogs", _db.AiRequestLogs.AsNoTracking());
            await WriteTableAsync("AuditLogs", _db.AuditLogs.AsNoTracking());

            var manifestEntry = archive.CreateEntry("_manifest.json", CompressionLevel.Optimal);
            await using var manifestStream = manifestEntry.Open();
            var manifest = new
            {
                ExportedAtUtc = nowUtc,
                ExportedAtCairo = cairoNow,
                CenterId = 1,
                TablesCount = tablesCount,
                TotalRows = totalRows,
                ExcludesSecretsAndPasswordHashes = true
            };
            var manifestBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(manifest, JsonOptions));
            await manifestStream.WriteAsync(manifestBytes, ct);
        }

        _audit.Stage(
            "BackupExported",
            "Database",
            "Center-1",
            null,
            new { FileName = fileName, Tables = tablesCount, Rows = totalRows },
            ipAddress);

        await _db.SaveChangesAsync(ct);

        return ServiceResult<BackupExportResultDto>.Success(new BackupExportResultDto(
            fileName,
            ms.ToArray(),
            tablesCount,
            totalRows));
    }

    public async Task<IReadOnlyList<AuditLogDto>> GetRecentBackupLogsAsync(int take = 10, CancellationToken ct = default)
    {
        if (!_currentUser.IsInRole(nameof(RoleName.Admin)))
            return Array.Empty<AuditLogDto>();

        return await _db.AuditLogs.AsNoTracking()
            .Where(a => a.Action == "BackupExported")
            .OrderByDescending(a => a.Timestamp)
            .Take(Math.Clamp(take, 1, 25))
            .Select(a => new AuditLogDto(
                a.Id,
                a.UserId,
                _db.Users.Where(u => u.Id == a.UserId).Select(u => u.Email).FirstOrDefault(),
                a.Action,
                a.EntityName,
                a.EntityId,
                a.OldValue,
                a.NewValue,
                a.Timestamp,
                a.IpAddress))
            .ToListAsync(ct);
    }
}
