using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;

namespace SmartCenter.Web.Helpers;

public static class ControllerResultHelper
{
    public static IActionResult? MapFailure(Controller controller, ServiceResult result)
    {
        if (result.Succeeded) return null;

        return result.FailureKind switch
        {
            FailureKind.Forbidden => controller.StatusCode(403),
            FailureKind.NotFound => controller.StatusCode(404),
            _ => null
        };
    }

    public static string ResolveWebRoot(IWebHostEnvironment env) =>
        string.IsNullOrWhiteSpace(env.WebRootPath)
            ? Path.Combine(env.ContentRootPath, "wwwroot")
            : env.WebRootPath;
}
