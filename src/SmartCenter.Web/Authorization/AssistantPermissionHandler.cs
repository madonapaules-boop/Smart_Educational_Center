using Microsoft.AspNetCore.Authorization;
using SmartCenter.BLL.Interfaces;

namespace SmartCenter.Web.Authorization;

public class AssistantPermissionRequirement : IAuthorizationRequirement
{
    public string PermissionKey { get; }

    public AssistantPermissionRequirement(string permissionKey)
    {
        PermissionKey = permissionKey;
    }
}

public class AssistantPermissionHandler : AuthorizationHandler<AssistantPermissionRequirement>
{
    private readonly IOwnershipService _ownershipService;

    public AssistantPermissionHandler(IOwnershipService ownershipService)
    {
        _ownershipService = ownershipService;
    }

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        AssistantPermissionRequirement requirement)
    {
        if (await _ownershipService.HasAssistantPermissionAsync(requirement.PermissionKey))
        {
            context.Succeed(requirement);
        }
    }
}
