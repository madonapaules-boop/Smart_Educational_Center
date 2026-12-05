using Microsoft.EntityFrameworkCore;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Center settings read/update service (name, logo, colors, contact, currency).
// ═══════════════════════════════════════════════════════════════════════════
public class CenterSettingsService : ICenterSettingsService
{
    private readonly ApplicationDbContext _db;
    private readonly IAuditService _audit;

    public CenterSettingsService(ApplicationDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<CenterSettingsDto> GetSettingsAsync(CancellationToken ct = default)
    {
        var center = await _db.Centers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == 1, ct)
                  ?? await _db.Centers.AsNoTracking().FirstOrDefaultAsync(ct);

        if (center == null)
        {
            return new CenterSettingsDto
            {
                Id = 1,
                Name = "السنتر التعليمي الذكي",
                PrimaryColor = "#1D4ED8",
                SecondaryColor = "#0F766E",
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

    public async Task<ServiceResult> UpdateSettingsAsync(CenterSettingsDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name))
        {
            return ServiceResult.Validation("Center name is required.");
        }

        if (string.IsNullOrWhiteSpace(dto.CurrencyLabel))
        {
            return ServiceResult.Validation("Currency label is required.");
        }

        var center = await _db.Centers.FirstOrDefaultAsync(c => c.Id == 1, ct)
                  ?? await _db.Centers.FirstOrDefaultAsync(ct);

        if (center == null)
        {
            center = new Center();
            _db.Centers.Add(center);
        }

        var oldSnapshot = new { center.Name, center.CurrencyLabel, center.PrimaryColor, center.SecondaryColor };

        center.Name = dto.Name.Trim();
        center.PrimaryColor = string.IsNullOrWhiteSpace(dto.PrimaryColor) ? null : dto.PrimaryColor.Trim();
        center.SecondaryColor = string.IsNullOrWhiteSpace(dto.SecondaryColor) ? null : dto.SecondaryColor.Trim();
        center.ContactPhone = string.IsNullOrWhiteSpace(dto.ContactPhone) ? null : dto.ContactPhone.Trim();
        center.ContactEmail = string.IsNullOrWhiteSpace(dto.ContactEmail) ? null : dto.ContactEmail.Trim();
        center.Address = string.IsNullOrWhiteSpace(dto.Address) ? null : dto.Address.Trim();
        center.CurrencyLabel = dto.CurrencyLabel.Trim();
        if (!string.IsNullOrWhiteSpace(dto.LogoPath))
        {
            center.LogoPath = dto.LogoPath;
        }

        _audit.Stage("CenterSettingsUpdated", nameof(Center), center.Id.ToString(), oldSnapshot, new
        {
            center.Name,
            center.CurrencyLabel,
            center.PrimaryColor,
            center.SecondaryColor
        });

        await _db.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }
}
