using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize]
public class GroupsController : Controller
{
    private readonly IGroupService _groupService;
    private readonly ICourseService _courseService;
    private readonly ITeacherService _teacherService;
    private readonly IRoomService _roomService;
    private readonly IAcademicTermService _termService;
    private readonly IStudentService _studentService;
    private readonly IOwnershipService _ownership;

    public GroupsController(
        IGroupService groupService,
        ICourseService courseService,
        ITeacherService teacherService,
        IRoomService roomService,
        IAcademicTermService termService,
        IStudentService studentService,
        IOwnershipService ownership)
    {
        _groupService = groupService;
        _courseService = courseService;
        _teacherService = teacherService;
        _roomService = roomService;
        _termService = termService;
        _studentService = studentService;
        _ownership = ownership;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        int? courseId = null,
        int? teacherId = null,
        bool? isActive = null,
        int page = 1,
        int pageSize = PagedResult<GroupListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _groupService.GetPagedAsync(search, courseId, teacherId, isActive, page, pageSize, ct);
        return View(new GroupsIndexViewModel
        {
            Results = results,
            Search = search,
            CourseId = courseId,
            TeacherId = teacherId,
            IsActive = isActive,
            CourseOptions = await _courseService.GetCourseOptionsAsync(ct),
            TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _groupService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var canManage = User.IsInRole(RoleNames.Admin)
            || (User.IsInRole(RoleNames.Assistant) && await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanManageSchedule, ct));

        var transferOptions = canManage
            ? (await _groupService.GetActiveGroupOptionsAsync(ct)).Where(g => g.Id != id).ToList()
            : new List<LookupOptionDto>();

        return View(new GroupDetailsViewModel
        {
            Group = result.Data!,
            CanManage = canManage,
            RoomOptions = canManage ? await _roomService.GetActiveRoomOptionsAsync(ct) : Array.Empty<LookupOptionDto>(),
            TermOptions = canManage ? await _termService.GetTermOptionsAsync(ct) : Array.Empty<LookupOptionDto>(),
            StudentOptions = canManage ? await _studentService.GetActiveStudentOptionsAsync(ct) : Array.Empty<LookupOptionDto>(),
            TransferGroupOptions = transferOptions
        });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken ct = default)
    {
        return View(new GroupFormViewModel
        {
            CourseOptions = await _courseService.GetCourseOptionsAsync(ct),
            TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct)
        });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(GroupFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.CourseOptions = await _courseService.GetCourseOptionsAsync(ct);
            model.TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct);
            return View(model);
        }

        var result = await _groupService.CreateAsync(new GroupFormDto
        {
            Name = model.Name,
            CourseId = model.CourseId,
            TeacherId = model.TeacherId,
            Capacity = model.Capacity,
            Level = model.Level,
            IsActive = model.IsActive
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create group.");
            model.CourseOptions = await _courseService.GetCourseOptionsAsync(ct);
            model.TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم إنشاء المجموعة بنجاح.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _groupService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var g = result.Data!;
        return View(new GroupFormViewModel
        {
            Id = g.Id,
            Name = g.Name,
            CourseId = g.CourseId,
            TeacherId = g.TeacherId,
            Capacity = g.Capacity,
            Level = g.Level,
            IsActive = g.IsActive,
            CourseOptions = await _courseService.GetCourseOptionsAsync(ct),
            TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct)
        });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(GroupFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.CourseOptions = await _courseService.GetCourseOptionsAsync(ct);
            model.TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct);
            return View(model);
        }

        var result = await _groupService.UpdateAsync(new GroupFormDto
        {
            Id = model.Id,
            Name = model.Name,
            CourseId = model.CourseId,
            TeacherId = model.TeacherId,
            Capacity = model.Capacity,
            Level = model.Level,
            IsActive = model.IsActive
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update group.");
            model.CourseOptions = await _courseService.GetCourseOptionsAsync(ct);
            model.TeacherOptions = await _teacherService.GetActiveTeacherOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تحديث بيانات المجموعة.";
        return RedirectToAction(nameof(Details), new { id = model.Id });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSchedule(
        int groupId,
        int scheduleRoomId,
        int scheduleTermId,
        DayOfWeek scheduleDayOfWeek,
        TimeSpan scheduleStartTime,
        TimeSpan scheduleEndTime,
        CancellationToken ct = default)
    {
        var result = await _groupService.AddScheduleAsync(new GroupScheduleCreateDto
        {
            GroupId = groupId,
            RoomId = scheduleRoomId,
            TermId = scheduleTermId,
            DayOfWeek = scheduleDayOfWeek,
            StartTime = scheduleStartTime,
            EndTime = scheduleEndTime
        }, ct);

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? $"تمت إضافة الموعد وتوليد {result.Data!.GeneratedSessionsCount} حصة تلقائياً."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSchedule(int scheduleId, int groupId, CancellationToken ct = default)
    {
        var result = await _groupService.DeleteScheduleAsync(scheduleId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إلغاء الموعد الأسبوعي والحصص المستقبلية المرتبطة به."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Enroll(int groupId, int enrollStudentId, CancellationToken ct = default)
    {
        var result = await _groupService.EnrollStudentAsync(groupId, enrollStudentId, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else if (result.Data!.Enrolled)
        {
            TempData["Success"] = "تم تسجيل الطالب في المجموعة بنجاح.";
        }
        else
        {
            TempData["Warning"] = $"المجموعة مكتملة؛ تم وضع الطالب في قائمة الانتظار (الترتيب: {result.Data.WaitlistPosition}).";
        }

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DropEnrollment(int enrollmentId, int groupId, CancellationToken ct = default)
    {
        var result = await _groupService.DropEnrollmentAsync(enrollmentId, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else if (result.Data.HasValue)
        {
            TempData["Success"] = "تم سحب الطالب وترقية الطالب التالي من قائمة الانتظار تلقائياً.";
        }
        else
        {
            TempData["Success"] = "تم سحب الطالب من المجموعة.";
        }

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Transfer(int enrollmentId, int groupId, int targetGroupId, CancellationToken ct = default)
    {
        var result = await _groupService.TransferStudentAsync(enrollmentId, targetGroupId, ct);
        if (!result.Succeeded)
        {
            TempData["Error"] = result.ErrorMessage;
        }
        else if (result.Data.HasValue)
        {
            TempData["Success"] = "تم نقل الطالب للمجموعة المستهدفة وترقية طالب من قائمة الانتظار تلقائياً.";
        }
        else
        {
            TempData["Success"] = "تم نقل الطالب إلى المجموعة المستهدفة بنجاح.";
        }

        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PromoteWaitlist(int waitlistEntryId, int groupId, CancellationToken ct = default)
    {
        var result = await _groupService.PromoteWaitlistEntryAsync(waitlistEntryId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تمت ترقية الطالب من قائمة الانتظار."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Details), new { id = groupId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelWaitlist(int waitlistEntryId, int groupId, CancellationToken ct = default)
    {
        var result = await _groupService.CancelWaitlistEntryAsync(waitlistEntryId, ct);
        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إلغاء طلب قائمة الانتظار."
            : result.ErrorMessage;
        return RedirectToAction(nameof(Details), new { id = groupId });
    }
}
