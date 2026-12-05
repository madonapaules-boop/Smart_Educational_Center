# UI/UX Design & Reusable RTL UI Kit (`docs/06-ui-ux/`)

> **Task:** `T1.5` — UI/UX Design and UI Kit  
> **Phase:** Phase 1 — Plan and Design  
> **Track:** DEPI (Digital Egypt Pioneers Initiative) — Full Stack .NET  
> **Goal:** One consistent look, page designs for every Part 8 route, and a reusable Arabic-first RTL/LTR Bootstrap 5 UI kit so Phase 2 & 3 views are built **without writing new CSS**.  
> **Handoff To:** All Phase 2 (`T2.1`–`T2.5`) and Phase 3 (`T3.1`–`T3.3`) view work, plus `T3.4` QA verification.

---

## 1. Deliverables Index

| Deliverable | Location | Scope |
|---|---|---|
| **1. UI/UX Guidelines (Part 15)** | [ui-ux-guidelines.md](ui-ux-guidelines.md) | Color tokens, Arabic-friendly typography (`Cairo`), 8px spacing scale, RTL/LTR rules, WCAG 2.1 AA accessibility, empty/loading/error states, and copy-paste component usage guide |
| **2. Wireframes & Mockups** | [wireframes-and-mockups.md](wireframes-and-mockups.md) | Visual mockups (`mockups/*.jpg`) + vector wireframes (`mockups/*.svg`) covering every Part 8 page across all 5 roles, Public Site, Auth, and Errors |
| **3. Shared Layouts & Error Pages** | [Views/Shared/](../../src/SmartCenter.Web/Views/Shared/) | `_Layout.cshtml`, `_PublicLayout.cshtml`, `_AuthLayout.cshtml`, `_SidebarNav.cshtml`, `Error403.cshtml`, `Error404.cshtml`, `Error500.cshtml`, `Error.cshtml` |
| **4. Reusable Partials** | [Views/Shared/](../../src/SmartCenter.Web/Views/Shared/) | `_PageHeader`, `_StatCard`, `_StatusBadge` (all Part 7.3 enums), `_DataTableToolbar`, `_Pagination`, `_FormField`, `_Alerts`, `_ConfirmModal`, `_ModalShell`, `_CalendarGrid`, `_EmptyState`, `_LoadingState` |
| **5. Theme CSS & Vanilla JS** | [wwwroot/css/](../../src/SmartCenter.Web/wwwroot/css/), [site.js](../../src/SmartCenter.Web/wwwroot/js/site.js) | Logical-property RTL/LTR stylesheet (`tokens.css` + `site.css`), Center color hooks, print rules, sidebar drawer, RTL/LTR switcher, confirm modal wiring, quiz timer module |
| **6. Interactive HTML Preview** | [ui-kit-preview.html](ui-kit-preview.html) | Standalone static browser harness exercising all kit components in RTL & LTR across desktop, tablet, and phone widths |

---

## 2. Baseline Integration Note (`T2.1` Handoff)

Per `README.md` and `docs/05-design/README.md`, `src/` is `[Pending baseline import]` during Phase 1. Therefore:
- All T1.5 Razor kit files are staged cleanly under `src/SmartCenter.Web/Views/Shared/*`, `src/SmartCenter.Web/wwwroot/css/*`, and `src/SmartCenter.Web/wwwroot/js/site.js`.
- **Zero missing-type compile dependencies:** All `.cshtml` files use only built-in ASP.NET Core MVC and .NET APIs (`CultureInfo.CurrentUICulture`, `User.IsInRole(...)`, `ViewData`, `TempData`), with explicit `// TODO(T2.1)` / `// TODO(T3.1)` markers where localization (`IStringLocalizer<SharedResource>`) and dynamic Center/Notification services plug in.
- When `T2.1` imports the baseline `.sln` into `src/`:
  1. Copy `Views/Shared/*`, `wwwroot/css/*`, and `wwwroot/js/site.js` into the baseline `<Project>.Web/` project (or keep `SmartCenter.Web` if matching).
  2. Wire `CultureController.SetCulture` (`CookieRequestCultureProvider`, default `"ar"`, supported `["ar", "en"]`).
  3. Set `ViewData["CenterName"]`, `ViewData["CenterLogoUrl"]`, `ViewData["CenterPrimaryColor"]`, `ViewData["CenterSecondaryColor"]`, and `ViewData["AiMode"]` from a shared action filter or base controller.

---

## 3. Acceptance Checklist (`T1.5`)

- [x] Wireframes and mockups created for every page group in Part 8 (`mockups/mockup-*.jpg` + `mockups/wf-*.svg`).
- [x] UI/UX guidelines documented (colors, Arabic typography, spacing, components, RTL rules, accessibility, empty/error/loading states).
- [x] Shared `_Layout` (plus `_PublicLayout`, `_AuthLayout`) with role-based navigation (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) and RTL/LTR switcher.
- [x] All reusable partials built (`_PageHeader`, `_StatCard`, `_StatusBadge`, `_DataTableToolbar`, `_Pagination`, `_FormField`, `_Alerts`, `_ConfirmModal`, `_ModalShell`, `_CalendarGrid`, `_EmptyState`, `_LoadingState`).
- [x] Dedicated error pages (`403`, `404`, `500`) built with zero stack-trace leakage.
- [x] Logical CSS verified so new Phase 2/3 pages compose existing classes without custom CSS across RTL/LTR at desktop, tablet, and mobile widths.
