using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.Resources;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Admin Center Settings page (name, logo upload, colors, contact, currency).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class SettingsController : Controller
{
    private readonly ICenterSettingsService _settingsService;
    private readonly IWebHostEnvironment _env;
    private readonly IOptions<UploadOptions> _uploadOptions;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public SettingsController(
        ICenterSettingsService settingsService,
        IWebHostEnvironment env,
        IOptions<UploadOptions> uploadOptions,
        IStringLocalizer<SharedResource> localizer)
    {
        _settingsService = settingsService;
        _env = env;
        _uploadOptions = uploadOptions;
        _localizer = localizer;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var dto = await _settingsService.GetSettingsAsync(ct);
        return View(new CenterSettingsViewModel
        {
            Name = dto.Name,
            LogoPath = dto.LogoPath,
            PrimaryColor = dto.PrimaryColor ?? "#1D4ED8",
            SecondaryColor = dto.SecondaryColor ?? "#0F766E",
            ContactPhone = dto.ContactPhone,
            ContactEmail = dto.ContactEmail,
            Address = dto.Address,
            CurrencyLabel = dto.CurrencyLabel
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CenterSettingsViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        string? uploadedLogoPath = model.LogoPath;
        if (model.LogoFile != null && model.LogoFile.Length > 0)
        {
            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(_env.ContentRootPath, "wwwroot")
                : _env.WebRootPath;

            var upload = await UploadValidationHelper.SaveValidatedFileAsync(
                model.LogoFile, webRoot, UploadCategories.Logos, _uploadOptions.Value, imageOnly: true, ct);

            if (!upload.Ok)
            {
                ModelState.AddModelError(nameof(model.LogoFile), upload.Error ?? "Invalid logo file.");
                return View(model);
            }

            uploadedLogoPath = upload.RelativePath;
        }

        var result = await _settingsService.UpdateSettingsAsync(new CenterSettingsDto
        {
            Name = model.Name,
            LogoPath = uploadedLogoPath,
            PrimaryColor = model.PrimaryColor,
            SecondaryColor = model.SecondaryColor,
            ContactPhone = model.ContactPhone,
            ContactEmail = model.ContactEmail,
            Address = model.Address,
            CurrencyLabel = model.CurrencyLabel
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Failed to update settings.");
            return View(model);
        }

        TempData["Success"] = _localizer["SavedSuccess"].Value;
        return RedirectToAction(nameof(Index));
    }
}
