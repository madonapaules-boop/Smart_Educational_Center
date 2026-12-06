using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.Web.Constants;
using SmartCenter.Web.Helpers;
using SmartCenter.Web.ViewModels;

namespace SmartCenter.Web.Controllers;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.5 | Owner: Finance Core | Status: IN-PROGRESS
// What exists: ExpensesController (Admin CRUD + Profit & Loss summary, FR34).
// ═══════════════════════════════════════════════════════════════════════════
[Authorize(Roles = RoleNames.Admin)]
public class ExpensesController : Controller
{
    private readonly IExpenseService _expenseService;

    public ExpensesController(IExpenseService expenseService)
    {
        _expenseService = expenseService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        string? search = null,
        string? category = null,
        DateTime? fromDateCairo = null,
        DateTime? toDateCairo = null,
        int page = 1,
        int pageSize = PagedResult<ExpenseListItemDto>.DefaultPageSize,
        CancellationToken ct = default)
    {
        var results = await _expenseService.GetPagedAsync(search, category, fromDateCairo, toDateCairo, page, pageSize, ct);
        return View(new ExpensesIndexViewModel
        {
            Results = results,
            Search = search,
            Category = category,
            FromDateCairo = fromDateCairo,
            ToDateCairo = toDateCairo,
            CategoryOptions = await _expenseService.GetDistinctCategoriesAsync(ct)
        });
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new ExpenseFormViewModel
        {
            DateCairo = CairoTimeHelper.ToCairo(DateTime.UtcNow).Date
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ExpenseFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _expenseService.CreateAsync(new ExpenseFormDto
        {
            Category = model.Category,
            Amount = model.Amount,
            DateCairo = model.DateCairo,
            Notes = model.Notes
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to save expense.");
            return View(model);
        }

        TempData["Success"] = "تم تسجيل المصروف بنجاح. / Expense recorded.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct = default)
    {
        var result = await _expenseService.GetForEditAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var d = result.Data!;
        return View(new ExpenseFormViewModel
        {
            Id = d.Id,
            Category = d.Category,
            Amount = d.Amount,
            DateCairo = d.DateCairo,
            Notes = d.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ExpenseFormViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _expenseService.UpdateAsync(new ExpenseFormDto
        {
            Id = model.Id,
            Category = model.Category,
            Amount = model.Amount,
            DateCairo = model.DateCairo,
            Notes = model.Notes
        }, ct);

        if (!result.Succeeded)
        {
            var mapped = ControllerResultHelper.MapFailure(this, result);
            if (mapped != null) return mapped;
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to update expense.");
            return View(model);
        }

        TempData["Success"] = "تم تحديث المصروف بنجاح. / Expense updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct = default)
    {
        var result = await _expenseService.DeleteAsync(id, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        TempData[result.Succeeded ? "Success" : "Error"] = result.Succeeded
            ? "تم حذف المصروف. / Expense deleted."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ProfitLoss(
        DateTime? fromDateCairo = null,
        DateTime? toDateCairo = null,
        CancellationToken ct = default)
    {
        var result = await _expenseService.GetProfitLossSummaryAsync(fromDateCairo, toDateCairo, ct);
        var mapped = ControllerResultHelper.MapFailure(this, result);
        if (mapped != null) return mapped;

        var summary = result.Data!;
        return View(new ProfitLossViewModel
        {
            FromDateCairo = summary.FromDateCairo,
            ToDateCairo = summary.ToDateCairo,
            Summary = summary
        });
    }
}
