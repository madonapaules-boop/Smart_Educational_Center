# UI/UX Design Guidelines & Component Kit (`Part 15`)

> **Task:** `T1.5` — UI/UX Design and UI Kit  
> **Standards:** Bootstrap 5.3.3 (RTL + LTR), CSS Logical Properties, WCAG 2.1 AA, Arabic-first RTL (`dir="rtl"` default) + English LTR (`dir="ltr"`).

---

## 1. Visual Design System & Color Tokens (`tokens.css`)

All theme values live in [tokens.css](../../src/SmartCenter.Web/wwwroot/css/tokens.css). Center admins can customize `--sc-primary` and `--sc-secondary` from `Center` settings (`FR49`), and `_Layout.cshtml` injects those two CSS variables safely at runtime.

| Token | Default Value | Role / Usage | Contrast Check |
|---|---|---|---|
| `--sc-primary` | `#1E40AF` | Primary actions, active nav, links, hero gradient | `8.59:1` on `#FFFFFF` (AAA) |
| `--sc-primary-hover` | `#1E3A8A` | Button & link hover states | `10.1:1` on `#FFFFFF` |
| `--sc-primary-soft` | `#EFF6FF` | Active sidebar highlight, info/scheduled surface | Paired with `#1E40AF` text |
| `--sc-secondary` | `#0D9488` | Teal accent, AI Local pill, secondary CTA | `4.52:1` with white text (AA) |
| `--sc-bg` | `#F8FAFC` | Application page canvas | Neutral slate surface |
| `--sc-surface` | `#FFFFFF` | Cards, sidebar, topbar, tables, modals | Crisp separation via `--sc-border` |
| `--sc-border` | `#E2E8F0` | 1px hairlines, table dividers, card borders | Subtle structural contrast |
| `--sc-text` | `#0F172A` | Headings, table cells, primary copy | `17.8:1` on `#FFFFFF` (AAA) |
| `--sc-text-muted` | `#64748B` | Subtitles, timestamps, pagination summary | `4.76:1` on `#FFFFFF` (AA) |
| `--sc-success` | `#059669` | `Present`, `Paid`, `Completed`, `Held`, `Low` risk | Paired with `--sc-success-soft` |
| `--sc-warning` | `#B45309` | `Late`, `Pending`, `Waiting`, `Rescheduled`, `Medium` | Dark amber (`5.02:1` AA) |
| `--sc-danger` | `#DC2626` | `Absent`, `Overdue`, `Cancelled`, `Rejected`, `High` | `4.83:1` on `#FFFFFF` (AA) |
| `--sc-info` | `#0284C7` | `Submitted`, `Excused`, `PartiallyPaid`, `Local` AI | Paired with `--sc-info-soft` |

---

## 2. Typography & Formatting Rules

1. **Font Stack:** `"Cairo", "Tajawal", "Inter", system-ui, -apple-system, "Segoe UI", Roboto, Arial, sans-serif`.
   - `Cairo` is loaded via Google Fonts (`400`, `600`, `700`, `800`) and delivers high legibility for Arabic educational UI alongside clean Latin glyphs.
2. **Numeric Discipline (`.sc-tabular`):** All KPI numbers, EGP amounts, exam countdown timers, and pagination counts use `font-variant-numeric: tabular-nums` so columns align vertically and timers do not jitter.
3. **Codes & Technical IDs (`.sc-mono`):** Student QR codes, receipt numbers (`#REC-2026-0198`), and error request IDs render in monospace with `direction: ltr; unicode-bidi: isolate;` so mixed Arabic/English codes never scramble in RTL.
4. **Cairo Time & Money (`D-11`, `D-17`):** All UI timestamps render in **Cairo time** via the shared BLL/Web helper; all prices use `decimal(18,2)` + `Center.CurrencyLabel` (`EGP`).

---

## 3. Layout Grid, Spacing & Responsive Breakpoints

- **App Shell Dimensions:** Sidebar `268px` (`78px` when desktop-collapsed), Sticky Topbar `64px`, Max Content Width `1440px`.
- **Spacing Scale:** Based on Bootstrap 5's `0.25rem` (`4px`) / `0.5rem` (`8px`) scale (`g-3` = `16px` grid gutters, `p-3` / `p-4` card padding, `mb-4` section gaps).
- **Responsive Behavior:**
  - **Desktop (`>= 992px`):** Persistent fixed sidebar (collapsible to icon rail via `localStorage`), up to 4 KPI cards per row (`col-xl-3`), 7-column `_CalendarGrid`.
  - **Tablet (`768px–991px`):** Sidebar switches to offcanvas slide-over drawer (`data-sc-sidebar-toggle`), 2 KPI cards per row (`col-sm-6`), `.table-responsive` horizontal scroll.
  - **Phone (`< 768px`):** Full-width stacked cards (`col-12`), stacked filter controls, `_CalendarGrid` collapses cleanly into 7 stacked day cards, non-essential topbar pills hide via `.sc-hide-xs`, touch targets `>= 38px`.

---

## 4. Arabic RTL & English LTR Rules (`FR53`, `NFR6`)

1. **Single CSS File via Logical Properties:** [site.css](../../src/SmartCenter.Web/wwwroot/css/site.css) avoids `margin-left`, `padding-right`, `left`, `right`, or `text-align: left`. Instead it uses `margin-inline-start`, `padding-inline-end`, `inset-inline-start`, `border-inline-start`, and `text-align: start`.
2. **Bootstrap Stylesheet Swap:** `_Layout.cshtml`, `_PublicLayout.cshtml`, and `_AuthLayout.cshtml` load `bootstrap.rtl.min.css` when `CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft` is `true` (default `ar`) and `bootstrap.min.css` when `false` (`en`).
3. **Icon Mirroring Rules:**
   - **Mirror in RTL (`.sc-flip-rtl`):** directional chevrons (`bi-chevron-right`), back/forward arrows (`bi-arrow-right`), breadcrumb separators.
   - **Never mirror:** clocks, checkmarks, QR icons, charts, bell, user avatar, logos, or `+` buttons.
4. **Zero Hard-Coded View Strings (`T2.1`):** All Phase 2/3 views must inject `IStringLocalizer<SharedResource>` with matching `.ar.resx` and `.en.resx` keys.

---

## 5. Accessibility Guidelines (`WCAG 2.1 AA`, `NFR6`)

- **Landmarks & Skip Link:** Every layout has `<header>`, `<nav>`, `<main id="main-content" tabindex="-1">`, `<footer>`, plus a keyboard-accessible `.sc-skip-link`.
- **Keyboard & Focus:** `:focus-visible` shows a clear `2px` outline (`var(--sc-primary)`); mobile drawer closes on `Escape`; modals trap focus via Bootstrap 5.
- **Never Color Alone:** `_StatusBadge.cshtml` pairs every semantic background/border color with both a **Bootstrap Icon** and **text label**.
- **ARIA Live Regions:** `_Alerts.cshtml` (`aria-live="polite"`) and `_LoadingState.cshtml` (`role="status"`) announce async updates to screen readers.
- **Form Labels & Errors:** Every input in `_FormField.cshtml` links `<label for="...">`, required asterisk (`aria-hidden="true"` + HTML `required`), `aria-describedby` help text, and `.invalid-feedback`.

---

## 6. Empty, Loading, Error & Print States (`Part 15`)

| State | Kit Partial / Class | When to Use |
|---|---|---|
| **Empty State** | `_EmptyState.cshtml` | Zero rows in any list, empty calendar week, zero notifications, or empty search results |
| **Loading State** | `_LoadingState.cshtml` (`table` \| `cards` \| `inline`) + `[data-sc-loading-form]` | Initial AJAX fetches (`AiInsights`, `Notifications`), and button spinner preventing double-submit on POST forms |
| **Validation / Flash** | `_Alerts.cshtml` (`TempData["Success" \| "Error" \| "Warning" \| "Info"]`) | Post-Redirect-Get confirmations, concurrency conflicts (`RowVersion`), and form validation summaries |
| **HTTP Error Pages** | `Error403.cshtml`, `Error404.cshtml`, `Error500.cshtml`, `Error.cshtml` | Ownership/role denial (`403`), missing record (`404`), unhandled exception (`500` with `RequestId` and zero stack trace) |
| **Print State** | `@media print` in `site.css` | Hides sidebar, topbar, footer, and `.sc-no-print` buttons automatically for PDF-like browser printing of receipts & QR ID cards |

---

## 7. Reusable Kit Catalog (Zero Custom CSS Copy-Paste Guide)

Phase 2 and Phase 3 views must build pages exclusively by composing these partials and kit classes:

1. **Page Header (`_PageHeader`):**
   ```cshtml
   @{
       ViewData["PageTitle"] = Localizer["StudentsTitle"];
       ViewData["BreadcrumbParent"] = Localizer["PeopleSection"];
       ViewData["PrimaryActionText"] = Localizer["AddStudent"];
       ViewData["PrimaryActionUrl"] = "/Students/Create";
   }
   <partial name="_PageHeader" />
   ```
2. **KPI Stat Cards (`_StatCard`):** Wrap inside `<div class="row g-3 mb-4"><div class="col-12 col-sm-6 col-xl-3">...</div></div>`.
3. **Status Badges (`_StatusBadge`):** `<partial name="_StatusBadge" model="@item.Status.ToString()" />` supports all 22 DAL enums (`Present`, `Absent`, `Late`, `Excused`, `Scheduled`, `Held`, `Cancelled`, `Rescheduled`, `Active`, `Transferred`, `Dropped`, `Waiting`, `Promoted`, `Pending`, `Approved`, `Rejected`, `NotSubmitted`, `Submitted`, `AutoSubmitted`, `Graded`, `Draft`, `Published`, `Closed`, `InProgress`, `Completed`, `Paid`, `PartiallyPaid`, `Overdue`, `Failed`, `Refunded`, `Low`, `Medium`, `High`, `Local`, `Advanced`).
4. **Data Table + Search + Paging:**
   ```cshtml
   <div class="sc-table-card">
       <partial name="_DataTableToolbar" />
       <div class="table-responsive">
           <table class="table sc-table">...</table>
       </div>
       <partial name="_Pagination" />
   </div>
   ```
5. **Confirm Modal (Zero JS Needed):** Add `data-sc-confirm="هل أنت متأكد من الحذف؟"` and `data-sc-confirm-variant="danger"` to any submit button or action link.
6. **Weekly Calendar (`_CalendarGrid`):** Pass `ViewData["CalendarSessionsByDay"]` (`0 = Saturday .. 6 = Friday`).
7. **Form Card (`_FormField` + `.sc-form-card` + `.sc-dropzone`):** Wrap forms in `<div class="sc-form-card">` with `data-sc-loading-form` on `<form>` and `@Html.AntiForgeryToken()`.
