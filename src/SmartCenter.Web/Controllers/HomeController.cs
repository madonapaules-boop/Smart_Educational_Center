using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.2 | Owner: Dashboards, Reports & Public Site | Status: DONE
// What exists: Public website controller (Home, Courses, Teachers, Schedule,
//              Contact, RegistrationRequest) with [AllowAnonymous] & zero PII.
// ═══════════════════════════════════════════════════════════════════════════
[AllowAnonymous]
public class HomeController : Controller
{
    private readonly IPublicSiteService _publicSite;
    private readonly IRegistrationRequestService _registrationService;

    public HomeController(
        IPublicSiteService publicSite,
        IRegistrationRequestService registrationService)
    {
        _publicSite = publicSite;
        _registrationService = registrationService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        var model = await _publicSite.GetHomeAsync(ct);
        ViewData["CenterName"] = model.Center.Name;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Courses(CancellationToken ct = default)
    {
        var courses = await _publicSite.GetCoursesAsync(ct);
        return View(courses);
    }

    [HttpGet]
    public async Task<IActionResult> Teachers(CancellationToken ct = default)
    {
        var teachers = await _publicSite.GetTeachersAsync(ct);
        return View(teachers);
    }

    [HttpGet]
    public async Task<IActionResult> Schedule(CancellationToken ct = default)
    {
        var schedule = await _publicSite.GetScheduleAsync(ct);
        return View(schedule);
    }

    [HttpGet]
    public async Task<IActionResult> Contact(CancellationToken ct = default)
    {
        var contact = await _publicSite.GetContactAsync(ct);
        return View(contact);
    }

    [HttpGet]
    public IActionResult Register(SmartCenter.DAL.Enums.RoleName? role = null)
    {
        var selectedRole = role ?? SmartCenter.DAL.Enums.RoleName.Student;
        ViewData["SelectedRole"] = selectedRole.ToString();
        return View(new PublicRegisterRequestViewModel { RequestedRole = selectedRole });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(PublicRegisterRequestViewModel model, CancellationToken ct = default)
    {
        ViewData["SelectedRole"] = model.RequestedRole.ToString();
        if (!ModelState.IsValid)
            return View(model);

        var result = await _registrationService.SubmitPublicRequestAsync(
            model.FullName, model.Email, model.Phone, model.RequestedRole, model.Notes, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to submit request.");
            return View(model);
        }

        TempData["Success"] = "تم استلام طلب التسجيل بنجاح وسيتم مراجعته من الإدارة.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Error() => View("~/Views/Shared/Error500.cshtml");

    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public new IActionResult StatusCode(int code) => code switch
    {
        403 => View("~/Views/Shared/Error403.cshtml"),
        404 => View("~/Views/Shared/Error404.cshtml"),
        _ => View("~/Views/Shared/Error500.cshtml")
    };
}
