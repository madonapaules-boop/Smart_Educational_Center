using System.Text.Json;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: IAuditService implementation staging AuditLog rows on shared DbContext.
// Notes:       Never calls SaveChangesAsync() (Part 13.2). Calling service saves once.
// ═══════════════════════════════════════════════════════════════════════════
public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(ApplicationDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public void Stage(
        string action,
        string entityName,
        string entityId,
        object? oldValue = null,
        object? newValue = null,
        string? ipAddress = null)
    {
        var log = new AuditLog
        {
            UserId = _currentUser.UserId ?? "system",
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValue = oldValue == null ? null : (oldValue as string ?? JsonSerializer.Serialize(oldValue)),
            NewValue = newValue == null ? null : (newValue as string ?? JsonSerializer.Serialize(newValue)),
            Timestamp = DateTime.UtcNow,
            IpAddress = ipAddress
        };

        _db.AuditLogs.Add(log);
    }
}
