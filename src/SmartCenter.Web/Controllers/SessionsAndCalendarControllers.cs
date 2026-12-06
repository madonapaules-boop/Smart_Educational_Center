using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

[Authorize]
public class SessionsController : Controller
{
    private readonly ISessionService _sessionService;
    private readonly IGroupService _groupService;
    private readonly IRoomService _roomService;
    private readonly IOwnershipService _ownership;

    public SessionsController(
        ISessionService sessionService,
        IGroupService groupService,
        IRoomService roomService,
        IOwnershipService ownership)
    {
        _sessionService = sessionService;
        _groupService = groupService;
        _roomService = roomService;
        _ownership = ownership;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        int? groupId = null,
        SessionStatus? status = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = PagedResult<SessionListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var canManage = User.IsInRole(RoleNames.Admin)
            || (User.IsInRole(RoleNames.Assistant) && await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanManageSchedule, ct));

        var results = await _sessionService.GetPagedAsync(groupId, status, fromDate, toDate, page, pageSize, ct);
        return View(new SessionsIndexViewModel
        {
            Results = results,
            GroupId = groupId,
            Status = status,
            FromDate = fromDate,
            ToDate = toDate,
            CanManage = canManage,
            GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct = default)
    {
        var result = await _sessionService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        ViewData["CanManageSessions"] = User.IsInRole(RoleNames.Admin)
            || (User.IsInRole(RoleNames.Assistant) && await _ownership.HasAssistantPermissionAsync(AssistantPermissions.CanManageSchedule, ct));

        return View(result.Data);
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? notes, CancellationToken ct = default)
    {
        var result = await _sessionService.CancelAsync(id, notes, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم إلغاء الحصة وإرسال إشعار للمتأثرين."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpGet]
    public async Task<IActionResult> Reschedule(int id, CancellationToken ct = default)
    {
        var result = await _sessionService.GetByIdAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var s = result.Data!;
        var cairoStart = CairoTimeConverter.ToCairo(s.StartAtUtc);
        var cairoEnd = CairoTimeConverter.ToCairo(s.EndAtUtc);

        return View(new SessionRescheduleViewModel
        {
            SessionId = s.Id,
            GroupName = s.GroupName,
            RoomId = s.RoomId ?? 0,
            CairoDate = cairoStart.Date,
            StartTime = cairoStart.TimeOfDay,
            EndTime = cairoEnd.TimeOfDay,
            Notes = s.Notes,
            RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct)
        });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reschedule(SessionRescheduleViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct);
            return View(model);
        }

        var result = await _sessionService.RescheduleAsync(new SessionRescheduleDto
        {
            SessionId = model.SessionId,
            RoomId = model.RoomId,
            CairoDate = model.CairoDate,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            Notes = model.Notes
        }, ct);

        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to reschedule session.");
            model.RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تم تغيير موعد الحصة وإشعار الطلاب وأولياء الأمور والمدرس.";
        return RedirectToAction(nameof(Details), new { id = model.SessionId });
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpGet]
    public async Task<IActionResult> Makeup(int? groupId = null, int? originalSessionId = null, CancellationToken ct = default)
    {
        var vm = new SessionMakeupViewModel
        {
            GroupId = groupId ?? 0,
            OriginalSessionId = originalSessionId,
            CancelOriginalSession = originalSessionId.HasValue,
            GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct),
            RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct)
        };

        if (originalSessionId.HasValue)
        {
            var orig = await _sessionService.GetByIdAsync(originalSessionId.Value, ct);
            if (orig.Succeeded && orig.Data != null)
            {
                vm.GroupId = orig.Data.GroupId;
                vm.RoomId = orig.Data.RoomId ?? 0;
            }
        }

        return View(vm);
    }

    [Authorize(Policy = PolicyNames.CanManageSchedule)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Makeup(SessionMakeupViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
        {
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            model.RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct);
            return View(model);
        }

        var result = await _sessionService.CreateMakeupAsync(new SessionMakeupDto
        {
            GroupId = model.GroupId,
            RoomId = model.RoomId,
            OriginalSessionId = model.OriginalSessionId,
            CancelOriginalSession = model.CancelOriginalSession,
            CairoDate = model.CairoDate,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            Notes = model.Notes
        }, ct);

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to create makeup session.");
            model.GroupOptions = await _groupService.GetActiveGroupOptionsAsync(ct);
            model.RoomOptions = await _roomService.GetActiveRoomOptionsAsync(ct);
            return View(model);
        }

        TempData["Success"] = "تمت إضافة الحصة التعويضية وإرسال الإشعارات.";
        return RedirectToAction(nameof(Details), new { id = result.Data });
    }
}

[Authorize]
public class CalendarController : Controller
{
    private readonly ICalendarService _calendarService;
    private readonly IGroupService _groupService;
    private readonly ITeacherService _teacherService;
    private readonly IRoomService _roomService;

    public CalendarController(
        ICalendarService calendarService,
        IGroupService groupService,
        ITeacherService teacherService,
        IRoomService roomService)
    {
        _calendarService = calendarService;
        _groupService = groupService;
        _teacherService = teacherService;
        _roomService = roomService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        DateTime? weekDate = null,
        int? groupId = null,
        int? teacherId = null,
        int? roomId = null,
        int? studentId = null,
        CancellationToken ct = default)
    {
        var result = await _calendarService.GetWeeklyCalendarAsync(weekDate, groupId, teacherId, roomId, studentId, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var cal = result.Data!;

        var sessionsByDay = new Dictionary<int, IEnumerable<(string Title, string TimeRange, string Room, string Status, string Url)>>();
        foreach (var grp in cal.Sessions.GroupBy(s => s.SaturdayWeekDayIndex))
        {
            sessionsByDay[grp.Key] = grp.Select(s =>
            {
                var start = CairoTimeConverter.ToCairo(s.StartAtUtc);
                var end = CairoTimeConverter.ToCairo(s.EndAtUtc);
                var title = s.IsMakeup ? $"★ {s.GroupName}" : s.GroupName;
                var timeRange = $"{start:HH:mm} - {end:HH:mm}";
                return (title, timeRange, s.RoomName, s.Status.ToString(), $"/Sessions/Details/{s.SessionId}");
            }).ToList();
        }

        ViewData["CalendarSessionsByDay"] = sessionsByDay;

        var vm = new WeeklyCalendarViewModel
        {
            Calendar = cal,
            WeekDate = cal.WeekStartCairo,
            GroupId = groupId,
            TeacherId = teacherId,
            RoomId = roomId,
            StudentId = studentId,
            GroupOptions = User.IsInRole(RoleNames.Admin) ? await _groupService.GetActiveGroupOptionsAsync(ct) : Array.Empty<LookupOptionDto>(),
            TeacherOptions = User.IsInRole(RoleNames.Admin) ? await _teacherService.GetActiveTeacherOptionsAsync(ct) : Array.Empty<LookupOptionDto>(),
            RoomOptions = User.IsInRole(RoleNames.Admin) ? await _roomService.GetActiveRoomOptionsAsync(ct) : Array.Empty<LookupOptionDto>()
        };

        return View(vm);
    }
}
