using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Interfaces;

namespace SmartCenter.Web.Helpers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Global action filter injecting Center branding (name, logo,
//              colors) and AI Mode into ViewData for T1.5 shared layouts.
// ═══════════════════════════════════════════════════════════════════════════
public class CenterBrandingActionFilter : IAsyncActionFilter
{
    private readonly ICenterSettingsService _settingsService;
    private readonly IOptions<AiOptions> _aiOptions;

    public CenterBrandingActionFilter(
        ICenterSettingsService settingsService,
        IOptions<AiOptions> aiOptions)
    {
        _settingsService = settingsService;
        _aiOptions = aiOptions;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.Controller is Controller controller)
        {
            var settings = await _settingsService.GetSettingsAsync(context.HttpContext.RequestAborted);
            controller.ViewData["CenterName"] = settings.Name;
            controller.ViewData["CenterLogoUrl"] = settings.LogoPath;
            controller.ViewData["CenterPrimaryColor"] = settings.PrimaryColor;
            controller.ViewData["CenterSecondaryColor"] = settings.SecondaryColor;
            controller.ViewData["CurrencyLabel"] = settings.CurrencyLabel;
            controller.ViewData["AiMode"] = _aiOptions.Value.Mode.ToString();
        }

        await next();
    }
}
