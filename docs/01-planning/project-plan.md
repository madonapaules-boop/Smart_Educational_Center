# Project Plan — Smart Educational Center Management Platform

> **Task:** T1.1 — Planning, Literature Review and Repository  
> **Scheduling Policy:** Per supervisor guidance, **no fixed calendar dates** are assigned. Phases and tasks are strictly ordered by dependency and execution waves across **3 Phases × 5 Tasks (15 Task Cards)**.

---

## 1. Execution Strategy & Phase Ordering

- **Team Model:** 5 Full Stack .NET developers working in parallel within each phase. Each team member claims one task card per phase (no task is permanently bound to a named individual).
- **Phase Ordering:**
  1. **Phase 1 (Plan and Design)** completes before Phase 2 starts. All 5 tasks (`T1.1`–`T1.5`) run in parallel once `T1.1` establishes the repo and baseline.
  2. **Phase 2 (Build the Core)** begins with **T2.1 merging first** (Day-1 handoff: full EF Core schema migration + shared service interfaces). Once `T2.1` merges into `develop`, tasks `T2.2`–`T2.5` execute in parallel.
  3. **Phase 3 (Smart Layer, Portals, QA and Delivery)** starts after the Phase 2 Gate passes. Tasks `T3.1`–`T3.3` execute in parallel; `T3.4` (QA) validates integrated flows as features land; `T3.5` (Final Delivery) consolidates documentation, lecturer feedback, demo readiness, and release tagging.
- **Cross-Task Coordination:** Tasks communicate strictly through shared BLL interfaces (`ICurrentUserService`, `INotificationService`, `IAuditService`, `IPdfService`, `IPaymentGateway`, `IAiService`, `IEmailSender`, `IConflictChecker`, `IOwnershipService`) using temporary `// TODO(Tx.y)` stubs if an upstream implementation is still in progress.

---

## 2. Gantt Chart (Ordered Execution Sequence — No Calendar Dates)

![Smart Educational Center Project Gantt Chart](gantt-chart.png)

> Vector source also available at [gantt-chart.svg](gantt-chart.svg).

```mermaid
gantt
    title Smart Educational Center — 3-Phase Ordered Plan (Relative Execution Units)
    dateFormat X
    axisFormat Step %s

    section Phase 1: Plan & Design
    T1.1 Planning, Lit Review & Repo Baseline   :p1_t1, 0, 2
    T1.2 Requirements Gathering                 :p1_t2, 1, 3
    T1.3 System Analysis & Behavior Models      :p1_t3, 1, 3
    T1.4 Architecture & Database Design         :p1_t4, 1, 3
    T1.5 UI/UX Design & RTL UI Kit              :p1_t5, 1, 3
    Phase 1 Gate (Merge & Tag phase-1-complete) :milestone, m1, 3, 0

    section Phase 2: Build the Core
    T2.1 Foundation, Schema v1 & Shared Interfaces (Merge First) :crit, p2_t1, 3, 5
    T2.2 People & Academic Structure            :p2_t2, 5, 8
    T2.3 Attendance, Content & Assignments      :p2_t3, 5, 8
    T2.4 Assessment Engine                      :p2_t4, 5, 8
    T2.5 Finance Core                           :p2_t5, 5, 8
    Phase 2 Gate (Merge & Tag phase-2-complete) :milestone, m2, 8, 0

    section Phase 3: Smart Layer, QA & Delivery
    T3.1 Notifications, Parent Portal & Payments :p3_t1, 8, 11
    T3.2 Dashboards, Reports & Public Website    :p3_t2, 8, 11
    T3.3 AI Module (Local Risk Score & Advanced) :p3_t3, 8, 11
    T3.4 Testing & Quality Assurance             :p3_t4, 9, 12
    T3.5 Final Documentation & Delivery          :p3_t5, 11, 13
    Phase 3 Gate (Final Release & Demo)          :milestone, m3, 13, 0
```

---

## 3. Milestones & Phase Gates

| Milestone | Sequence Point | Exit / Acceptance Criteria |
|---|---|---|
| **M1.1 — Engineering Baseline Ready** | Early Phase 1 | `T1.1` repo structure, `develop` branch, templates, 15 GitHub issues, and imported baseline code building with passing tests. |
| **M1.2 — Phase 1 Gate (`phase-1-complete`)** | End of Phase 1 | All 5 Phase-1 PRs (`T1.1`–`T1.5`) merged into `develop` → `main`; planning, requirements, analysis diagrams, ERD/schema, and RTL UI kit complete. |
| **M2.1 — Schema v1 & Shared Interfaces Live** | Early Phase 2 | `T2.1` merged first into `develop`: all Appendix C entities, single migration applied cleanly, `DbSeeder`, Identity roles, and shared interface stubs available to `T2.2`–`T2.5`. |
| **M2.2 — Phase 2 Gate (`phase-2-complete`)** | End of Phase 2 | All **Must** features (`T2.1`–`T2.5`) working end-to-end on seeded demo data; `develop` builds with zero warnings, migrations apply cleanly, tests pass; merged to `main`. |
| **M3.1 — Smart Layer & Portals Integrated** | Mid/Late Phase 3 | `T3.1`, `T3.2`, `T3.3` merged into `develop`: notifications, parent portal, sandbox payment, dashboards, reports, public site, and offline AI Risk Score functional. |
| **M3.2 — QA Sign-Off** | Late Phase 3 | `T3.4` completes unit, integration, security (RBAC/ownership/upload/anti-forgery), UAT scripts, and host performance check (`< 2s` target). |
| **M3.3 — Phase 3 Gate (`phase-3-complete` / Final Delivery)** | End of Phase 3 | `T3.5` completes user manual, technical docs, README run guide, deployment notes, presentation, DEPI infographic, lecturer feedback integration, and release tag on `main`. |

---

## 4. Deliverables Summary by Phase

| Phase | Deliverables |
|---|---|
| **Phase 1 — Plan & Design** | `docs/01-planning/*` (proposal, plan, Gantt chart & image, task/roles matrix, risk assessment, KPIs), `docs/02-literature-review.md`, `CONTRIBUTING.md`, `.github/*`, `README.md` skeleton, 15 GitHub issues, imported baseline (`T1.1`); `docs/03-requirements/*` (`T1.2`); `docs/04-analysis/*` (`T1.3`); `docs/05-design/*` (`T1.4`); `docs/06-ui-ux/*` & RTL UI Kit in `Views/Shared`, `wwwroot/css`, `wwwroot/js/site.js` (`T1.5`). |
| **Phase 2 — Build the Core** | Single EF Core migration + entities + enums + `DbSeeder` + security/localization/shared services (`T2.1`); People, Academic Terms, Courses, Groups, Rooms, Schedules, Sessions, Calendar, Conflict Checker (`T2.2`); Manual & QR Attendance, Lectures, Assignments & Submissions (`T2.3`); Topic/Question Bank, Timed Quiz Engine, Auto/Manual Grading, Exam Analytics, Gradebook (`T2.4`); Plans, Discounts, Subscriptions, Installments, Payments, PDF Receipts, Expenses, Teacher Payouts (`T2.5`). |
| **Phase 3 — Smart Layer, Portals, QA & Delivery** | Full `INotificationService` (in-app + SMTP + `wa.me`), Announcements, Parent Portal, Paymob Sandbox/Mock Gateway + Webhook, Student Survey (`T3.1`); 5 Role Dashboards, PDF/Excel Reports, Parent Progress PDF, Public Website, Backup Export (`T3.2`); `IAiService` Local & Advanced modes, Risk Score, Summarizer, Question Generator, Study Plan (`T3.3`); `docs/08-testing/*`, automated unit/integration/security tests, bug log, UAT & performance verification (`T3.4`); `docs/09-final/*`, final `README.md`, presentation, DEPI infographic, lecturer feedback update, release tag (`T3.5`). |

---

## 5. Resource Plan

| Resource Category | Allocation / Specification |
|---|---|
| **Human Resources** | **5 Full Stack .NET Developers** (each owns 1 task per phase = 3 tasks total per developer) + **1 Academic Supervisor** ("the Eng.", DEPI instructor). |
| **Financial Budget** | **0 EGP** (zero monetary budget; free/community tools and academic demo environments only). |
| **Development Stack** | ASP.NET Core MVC (C#), Razor Views, Bootstrap 5 RTL, Vanilla JS; Entity Framework Core + SQL Server; ASP.NET Identity; xUnit + Moq/NSubstitute + EF InMemory/SQLite. |
| **Approved Libraries** | `MailKit` (SMTP email), `QuestPDF` Community (PDF receipts/reports — verify license terms), `ClosedXML` (Excel import/export), `QRCoder` + browser JS QR scanner. |
| **External Integrations (Demo/Free)** | SMTP via free provider (e.g., Gmail App Password); Paymob **Sandbox** + **Mock** payment adapter; optional Gemini free-tier API key (off by default; Local AI requires no key or internet). |
| **Infrastructure & Hosting** | Local SQL Server per developer (synchronized via EF Migrations + `DbSeeder`); GitHub repository + GitHub Projects board; standard **ASP.NET shared hosting with SQL Server** (deployed manually via FTP/Web Deploy; no Docker or CI/CD server). |
