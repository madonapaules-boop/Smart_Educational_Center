using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.Web.Constants;

namespace SmartCenter.Web.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: ICurrentUserService reading HttpContext claims + ClaimsPrincipalFactory
//              populating StudentId/ParentId/TeacherId/AssistantId claims on sign-in.
// ═══════════════════════════════════════════════════════════════════════════
public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;
    public string? UserId => User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? Email => User?.FindFirstValue(ClaimTypes.Email) ?? User?.Identity?.Name;
    public string? RoleName => User?.FindFirstValue(ClaimTypes.Role);
    public int? StudentId => TryParseInt(User?.FindFirstValue(ClaimTypesExtra.StudentId));
    public int? ParentId => TryParseInt(User?.FindFirstValue(ClaimTypesExtra.ParentId));
    public int? TeacherId => TryParseInt(User?.FindFirstValue(ClaimTypesExtra.TeacherId));
    public int? AssistantId => TryParseInt(User?.FindFirstValue(ClaimTypesExtra.AssistantId));
    public bool IsInRole(string role) => User?.IsInRole(role) ?? false;

    private static int? TryParseInt(string? raw) => int.TryParse(raw, out var val) ? val : null;
}

public class AppClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
{
    private readonly ApplicationDbContext _db;

    public AppClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> optionsAccessor,
        ApplicationDbContext db)
        : base(userManager, roleManager, optionsAccessor)
    {
        _db = db;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(ClaimTypesExtra.FullName, user.FullName));

        var studentId = await _db.Students.AsNoTracking()
            .Where(s => s.UserId == user.Id)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();
        if (studentId.HasValue)
            identity.AddClaim(new Claim(ClaimTypesExtra.StudentId, studentId.Value.ToString()));

        var parentId = await _db.Parents.AsNoTracking()
            .Where(p => p.UserId == user.Id)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync();
        if (parentId.HasValue)
            identity.AddClaim(new Claim(ClaimTypesExtra.ParentId, parentId.Value.ToString()));

        var teacherId = await _db.Teachers.AsNoTracking()
            .Where(t => t.UserId == user.Id)
            .Select(t => (int?)t.Id)
            .FirstOrDefaultAsync();
        if (teacherId.HasValue)
            identity.AddClaim(new Claim(ClaimTypesExtra.TeacherId, teacherId.Value.ToString()));

        var assistantId = await _db.Assistants.AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .Select(a => (int?)a.Id)
            .FirstOrDefaultAsync();
        if (assistantId.HasValue)
            identity.AddClaim(new Claim(ClaimTypesExtra.AssistantId, assistantId.Value.ToString()));

        return identity;
    }
}
