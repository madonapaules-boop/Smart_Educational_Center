using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize(Roles = RoleNames.Admin)]
public class AuditLogsController : Controller
{
    private readonly IAuditLogQueryService _auditQuery;

    public AuditLogsController(IAuditLogQueryService auditQuery)
    {
        _auditQuery = auditQuery;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? entityName = null,
        string? search = null,
        int page = 1,
        int pageSize = PagedResult<AuditLogDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _auditQuery.GetLogsAsync(entityName, search, page, pageSize, ct);
        return View(new AuditLogsIndexViewModel
        {
            Results = results,
            EntityName = entityName,
            Search = search
        });
    }
}
