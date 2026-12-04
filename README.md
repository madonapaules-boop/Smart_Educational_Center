# Smart Educational Center Management Platform

> **DEPI Graduation Project — Full Stack .NET Track**  
> *"The complete operating system for the Egyptian tutoring center: management + teaching tools + parent follow-up + transparent AI early warning."*

---

## Overview

**Smart Educational Center Management Platform** is a single-center ASP.NET Core MVC web application built to replace fragmented paper registers, Excel gradebooks, fee notebooks, and informal WhatsApp groups in small and medium Egyptian tutoring centers (*Sanater*).

### Roles
1. **Admin / Owner (`Admin`):** Full center setup, people management, registration approvals, assistant permissions, finance, reports, AI insights, audit log, and backup export.
2. **Teacher (`Teacher`):** Own groups, attendance, lectures (+ AI summary), assignments & grading, question bank, online quizzes/exams (+ AI draft generation), gradebook, and announcements.
3. **Assistant (`Assistant`):** Operational door workflows restricted by admin-configured permissions (QR/manual attendance, fee collection, student search, schedule).
4. **Student (`Student`):** Personal schedule, group lectures, assignment submissions, timed online quizzes, grades, attendance, dues/payments, AI study plan, and notifications.
5. **Parent (`Parent`):** Read-only progress tracking for linked children only (attendance, grades, teacher notes), downloadable progress report PDF, and online dues payment.

---

## Tech Stack

| Layer | Technology |
|---|---|
| **Web / UI** | ASP.NET Core MVC (C#), Razor Views, Bootstrap 5 RTL (Arabic default + English LTR), Vanilla JS |
| **Business Logic** | 3-tier BLL Services with shared Interfaces & Dependency Injection |
| **Data Access** | Entity Framework Core + SQL Server (Code-First Migrations) |
| **Authentication** | ASP.NET Identity (Cookie Auth + Role & Policy/Ownership Authorization) |
| **Integrations & Libraries** | `MailKit` (SMTP), `QuestPDF` Community (PDFs), `ClosedXML` (Excel), `QRCoder` (QR IDs), Paymob Sandbox + Mock Adapter |
| **AI Layer (`IAiService`)** | Offline-first **Local** mode (explainable Risk Score, extractive summary, MCQ generator, study plan) + optional **Advanced** LLM mode (no PII sent externally) |
| **Testing** | xUnit, Moq / NSubstitute, EF Core InMemory / SQLite |

---

## Repository Structure

```text
SmartCenter/
├─ .github/
│  ├─ ISSUE_TEMPLATE/          # Task card & schema-change issue templates
│  └─ PULL_REQUEST_TEMPLATE.md # Standard PR checklist
├─ docs/
│  ├─ 01-planning/             # T1.1: Proposal, plan, Gantt chart, matrix, risks, KPIs
│  ├─ 02-literature-review.md  # T1.1: Competitor study (+ T3.5 lecturer feedback)
│  ├─ 03-requirements/         # T1.2: Stakeholder analysis, user stories, use cases, traceability
│  ├─ 04-analysis/             # T1.3: Use case, DFD, sequence, activity, state diagrams
│  ├─ 05-design/               # T1.4: Architecture, ERD, schema, security & AI design
│  ├─ 06-ui-ux/                # T1.5: Wireframes, mockups, UI/UX guidelines
│  ├─ 07-implementation/       # T2.x & T3.x implementation notes
│  ├─ 08-testing/              # T3.4: Test plan, security tests, UAT, bug log
│  └─ 09-final/                # T3.5: User manuals, technical docs, slides, infographic
├─ src/                        # Solution & 3-tier projects (DAL / BLL / Web / Tests) [Pending baseline import]
├─ CONTRIBUTING.md             # Branching, commit conventions, coding standards, DoD
├─ README.md                   # This file (skeleton; finalized in T3.5)
└─ SMART_CENTER_PROJECT_CONTEXT.md  # Single source of truth for team & AI assistants
```

---

## Configuration & Secrets

Never commit secrets to the repository. Locally, configure secrets using `dotnet user-secrets` (and via the hosting panel in production). Expected secret key names:

- `ConnectionStrings:DefaultConnection`
- `Smtp:Host` / `Smtp:User` / `Smtp:Password`
- `Paymob:ApiKey` / `Paymob:HmacSecret`
- `AI:ApiKey` *(optional; `AI:Mode` defaults to `Local` and requires no API key)*

---

## Baseline & Run Guide *(Skeleton — Finalized in T3.5)*

> **Current Status (Phase 1 / T1.1):** Planning, literature review, and repository governance are established. The teammate's single-center baseline zip is pending import into `src/` before build and test verification can run.

Once the baseline solution is imported into `src/`:
```powershell
# Restore, build, apply migrations, and run tests
dotnet restore src/<Solution>.sln
dotnet build src/<Solution>.sln
dotnet ef database update --project src/<Project>.DAL --startup-project src/<Project>.Web
dotnet test src/<Solution>.sln
```

---

## Project Phases (3 Phases × 5 Tasks)

1. **Phase 1 — Plan and Design (`T1.1`–`T1.5`):** Planning & baseline, requirements, analysis diagrams, architecture/DB design, RTL UI kit.
2. **Phase 2 — Build the Core (`T2.1`–`T2.5`):** Foundation/schema (`T2.1` merges first), people & academic structure, attendance/content/assignments, assessment engine, finance core.
3. **Phase 3 — Smart Layer, Portals, QA & Delivery (`T3.1`–`T3.5`):** Notifications/parent portal/online payment, dashboards/reports/public site, AI module, QA/security testing, final delivery.

See [CONTRIBUTING.md](CONTRIBUTING.md) for branching, coding standards, and PR rules, and [SMART_CENTER_PROJECT_CONTEXT.md](SMART_CENTER_PROJECT_CONTEXT.md) for the complete project specification.
