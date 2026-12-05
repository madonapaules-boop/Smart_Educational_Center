# Wireframes & Visual Mockups (`Part 8` Complete Coverage)

> **Task:** `T1.5` — UI/UX Design and UI Kit  
> **Scope:** Every page group in `SMART_CENTER_PROJECT_CONTEXT.md` Part 8 (`Home`, `Account`, `Dashboard`, `Students`, `Parents`, `Teachers`, `Assistants`, `RegistrationRequests`, `Users`, `AcademicTerms`, `Courses`, `Groups`, `Rooms`, `Sessions`, `Calendar`, `Attendance`, `Lectures`, `Assignments`, `Topics`, `Questions`, `Quizzes`, `Gradebook`, `Plans`, `Subscriptions`, `Payments`, `Expenses`, `TeacherPayRules`, `Reports`, `Notifications`, `Announcements`, `Feedback`, `AiInsights`, `AuditLogs`, `Settings`, `Backup`, and `Error 403/404/500`).

---

## 1. High-Resolution UI Mockups

### 1.1 Admin Dashboard (Arabic RTL — Desktop)
![Admin Dashboard RTL Mockup](mockups/mockup-01-admin-dashboard-rtl.jpg)
- **Kit Composition:** `_Layout` (`Admin` role in `_SidebarNav`), `4 × _StatCard`, `_CalendarGrid` summary widget, AI High-Risk snapshot card (`_StatusBadge` `High`/`Medium`/`Low`), recent payments `.sc-table-card` with `_StatusBadge` (`Paid`/`Overdue`/`Pending`).

### 1.2 Student Timed Online Quiz Player (Arabic RTL)
![Timed Online Quiz Player RTL Mockup](mockups/mockup-02-student-quiz-player-rtl.jpg)
- **Kit Composition:** `_Layout` (`Student` role), `.sc-quiz-bar` sticky exam bar + `.sc-timer-pill` + `SmartCenter.initQuizTimer`, `.sc-question-grid` side navigator, `.sc-option-card` radio selections, autosave badge.

### 1.3 Parent Portal & Mobile Assistant QR Check-In
![Parent Portal and Mobile QR Check-In Mockup](mockups/mockup-03-parent-portal-and-mobile-qr.jpg)
- **Kit Composition:** Desktop Parent Portal (`_PageHeader`, child selector tabs, `_StatCard`, overdue installment alert + online pay CTA, Progress Report PDF button) + `375px` mobile Assistant QR Check-In (`POST /Attendance/QrCheckIn`).

### 1.4 Finance, Payments, Overdue Reminders & Official PDF Receipt Preview
![Finance Payments and Receipts Mockup](mockups/mockup-04-finance-payments-and-receipts.jpg)
- **Kit Composition:** `3 × _StatCard`, `.sc-table-card` + `_DataTableToolbar` + `_StatusBadge` + `wa.me` & PDF Receipt buttons, side receipt preview card (`.sc-card` + `@media print`), PDF/Excel export actions.

---

## 2. Complete Part 8 Wireframe Sheets (`wf-01` – `wf-07`)

### `WF-01` — Public Website, Authentication & Error Pages
- **Routes Covered:** `Home/Index`, `Home/Courses`, `Home/Teachers`, `Home/Schedule`, `Home/Contact`, `Home/Register`, `Account/Login`, `Account/ForgotPassword`, `Account/ResetPassword`, `Error403`, `Error404`, `Error500`.

![WF-01 Public Website and Auth Wireframe](mockups/wf-01-public-and-auth.svg)

### `WF-02` — 5 Role-Specific Dashboards (`FR41`)
- **Routes Covered:** `Dashboard/Index` tailored per role (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`).

![WF-02 Role Dashboards Wireframe](mockups/wf-02-dashboards-5-roles.svg)

### `WF-03` — People, Academic Structure & Weekly Calendar (`T2.1`, `T2.2`)
- **Routes Covered:** `Students` (+ QR ID card & Excel import), `Parents` (+ `ParentStudent` linking), `Teachers`, `Assistants` (+ `BR-14` permissions), `RegistrationRequests`, `Users`, `AcademicTerms`, `Courses`, `Groups` (+ Waitlist & Transfer), `Rooms`, `Sessions`, `Calendar`.

![WF-03 People and Academic Structure Wireframe](mockups/wf-03-people-and-academic.svg)

### `WF-04` — Attendance, Lectures & Assignments (`T2.3`)
- **Routes Covered:** `Attendance` (Manual upsert, Camera QR Check-In, History & Absence Report), `Lectures` (File upload `.sc-dropzone` + Video link + AI Summary partial), `Assignments` (Create, Student Submit with `IsLate`, Teacher Grade & Feedback).

![WF-04 Attendance Content and Assignments Wireframe](mockups/wf-04-attendance-content-assignments.svg)

### `WF-05` — Assessment Engine & Unified Gradebook (`T2.4`)
- **Routes Covered:** `Topics`, `Questions` (+ AI Draft Generator review modal), `Quizzes` (Builder, Publish/Close, Timed Attempt Player, Answer Review, Manual Written Grading, Analytics), `Gradebook` (Group & Student unified table).

![WF-05 Assessment and Gradebook Wireframe](mockups/wf-05-assessment-and-gradebook.svg)

### `WF-06` — Finance, Online Payment, Reports, Notifications & AI Insights (`T2.5`, `T3.1`–`T3.3`)
- **Routes Covered:** `Plans`, `Subscriptions` (+ Installments), `Payments` (+ Offline Receipt PDF, Paymob Sandbox / Mock Online Checkout, Webhook confirmation), `Expenses` (P&L), `TeacherPayRules`, `Reports` (PDF & Excel), `Notifications`, `Announcements`, `Feedback`, `AiInsights` (Risk Score list + Student Study Plan), `AuditLogs`, `Settings`, `Backup`.

![WF-06 Finance Reports Notifications and AI Wireframe](mockups/wf-06-finance-reports-and-ai.svg)

### `WF-07` — Responsive RTL / LTR Breakpoints (`Desktop`, `Tablet`, `Phone`)
- **Verification Matrix:** Shows sidebar-to-drawer collapse, logical CSS property mirroring, calendar grid stacking, and touch-target rules at `>= 992px`, `768px–991px`, and `375px`.

![WF-07 Responsive RTL and LTR Breakpoints Wireframe](mockups/wf-07-responsive-rtl-ltr-breakpoints.svg)
