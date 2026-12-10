# Smart Educational Center Management Platform

> **DEPI Graduation Project — Full Stack .NET Track**  
> *"The complete operating system for the Egyptian tutoring center: management + teaching tools + parent follow-up + transparent AI early warning."*

---

## Quick Graduation Deliverables Index

| Deliverable | Repository Path | Description |
|---|---|---|
| **1. Source Code** | [`src/`](src/) | Full 3-tier ASP.NET Core MVC solution (`SmartCenter.Web`, `SmartCenter.BLL`, `SmartCenter.DAL`, `SmartCenter.Tests`) |
| **2. Database Files & ERD** | [`database/`](database/) | Idempotent SQL script ([`SmartCenterDb.sql`](database/SmartCenterDb.sql)), EF Core Migrations (`SchemaV1`), and ERD diagrams |
| **3. Project Documentation (PDF)** | [`Project-Documentation.pdf`](docs/09-final/Project-Documentation.pdf) | Complete project report covering problem statement, objectives, features, architecture, ERD, and live screenshots |
| **4. API Documentation** | [`API-Documentation.md`](docs/09-final/API-Documentation.md) | Complete specification of internal JSON/AJAX APIs, HMAC payment webhooks, security policies, and MVC routes |
| **5. Presentation (PPTX / PDF)** | [`Presentation.pptx`](docs/09-final/Presentation.pptx) · [`presentation.pdf`](docs/09-final/presentation.pdf) | Executive 9-slide PowerPoint presentation covering concept, 5 role portals, architecture, ERD, UI, and results |
| **6. Final User & Tech Guides** | [`docs/09-final/`](docs/09-final/README.md) | User manual, technical architecture, deployment guide, live UI screenshots, and DEPI infographic |

---

## 1. Overview & Key Capabilities

**Smart Educational Center Management Platform** is an Arabic-first (RTL default) and English (LTR) ASP.NET Core MVC web application built to run an Egyptian tutoring center (*Center*) end-to-end:

- **5 Role-Based Portals with Dynamic Role Themes:** Frosted 4-portal entry selector (`Student`, `Teacher`, `Assistant`, `Parent`) + `Admin` console, where signing into each portal automatically themes the workspace to match the role icon color (Navy, Emerald, Orange, Purple).
- **Academic & Scheduling Engine:** Terms, courses, rooms, groups with capacity & waitlists, weekly schedules with automatic session generation, and `IConflictChecker` (teacher/room/student overlap prevention).
- **Attendance & Learning Loop:** Manual + browser-camera QR check-in, automatic parent absence alerts, group-scoped lectures, assignments with `IsLate` tracking, topic-tagged question bank, timed online quizzes (autosave + auto-submit + auto/manual grading), analytics, and gradebook.
- **Finance & Online Payments:** Monthly/term/per-session plans, discounts/scholarships, installments, cash/transfer/wallet payments, QuestPDF receipts, expenses & P&L, teacher revenue-share payouts, and Paymob Sandbox + offline Mock payment gateway with HMAC-SHA512 idempotent webhooks.
- **Communication & Reporting:** Live topbar notification badge & dropdown, MailKit SMTP email, announcements, one-click `wa.me` WhatsApp links, student feedback survey, role dashboards, PDF/Excel report exports, parent progress report PDF, public website, audit logs, and admin backup export.
- **Offline-First Explainable AI (`IAiService`):** Default `Local` mode (zero API key, zero internet, zero PII sent externally) computes an explainable 0–100 `Risk Score` with reasons, extractive lecture summaries, draft MCQ/True-False questions, and weak-topic study plans, with optional `Advanced` (Gemini) fallback.

---

## 2. Technologies Used

| Layer | Technologies & Libraries |
|---|---|
| **Backend & Framework** | `.NET 10.0`, `ASP.NET Core MVC`, `C#`, Dependency Injection |
| **Database & ORM** | `Entity Framework Core 10` (Code-First Migrations), `Microsoft SQL Server` / `LocalDB` |
| **Authentication & Security** | `ASP.NET Core Identity`, Role & Policy Authorization, `IOwnershipService`, Anti-Forgery (CSRF), Audit Trail |
| **Frontend & Styling** | `Razor Views`, `Bootstrap 5 (RTL & LTR)`, `Bootstrap Icons`, Custom Role CSS Tokens, Vanilla JavaScript |
| **Documents & Data Export** | `QuestPDF Community` (Receipts & Reports), `ClosedXML` (Excel Exports & Import), `QRCoder` |
| **Integrations & AI** | `MailKit` (SMTP), `Paymob` Sandbox + Offline Mock Gateway (HMAC-SHA512), Local Explainable AI + Gemini Adapter |
| **Testing** | `xUnit` (`SmartCenter.Tests`) |

---

## 3. System Requirements

- **.NET SDK:** `.NET 10.0 SDK` (`10.0.x` or later)
- **Database:** Microsoft SQL Server (`LocalDB` `(localdb)\MSSQLLocalDB` for local dev, or SQL Server 2019+/Express)
- **EF Core CLI (optional if applying SQL script directly):** `dotnet tool install --global dotnet-ef`
- **Browser:** Modern Microsoft Edge or Google Chrome (for RTL/LTR UI and browser-camera QR scanning)

---

## 4. Installation & Quick Start (Local Run)

### Step 1: Clone the Repository
```powershell
git clone https://github.com/madonapaules-boop/Smart_Educational_Center.git
cd Smart_Educational_Center
```

### Step 2: Restore, Build & Set Up Database
```powershell
dotnet restore src/SmartCenter.sln
dotnet build src/SmartCenter.sln --no-restore
dotnet ef database update --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
```
*(Alternatively, create `SmartCenterDb` in SQL Server Management Studio and execute [`database/SmartCenterDb.sql`](database/SmartCenterDb.sql).)*

### Step 3: Configuration & Secrets (Optional for Offline Demo)
The app runs out-of-the-box in `Development` using `LocalDB`, `AI:Mode = Local`, and `Paymob:UseMock = true` with **zero external keys**.  
For custom SMTP, Paymob Sandbox, or Gemini `Advanced` AI, use `dotnet user-secrets` (never commit secrets):

```powershell
dotnet user-secrets init --project src/SmartCenter.Web
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your-sql-connection>" --project src/SmartCenter.Web
dotnet user-secrets set "Smtp:Host" "<smtp-host>" --project src/SmartCenter.Web
dotnet user-secrets set "Smtp:User" "<smtp-user>" --project src/SmartCenter.Web
dotnet user-secrets set "Smtp:Password" "<smtp-password>" --project src/SmartCenter.Web
dotnet user-secrets set "Paymob:ApiKey" "<paymob-api-key>" --project src/SmartCenter.Web
dotnet user-secrets set "Paymob:HmacSecret" "<paymob-hmac-secret>" --project src/SmartCenter.Web
dotnet user-secrets set "AI:ApiKey" "<gemini-api-key>" --project src/SmartCenter.Web
```

### Step 4: Run the Application
```powershell
dotnet run --project src/SmartCenter.Web --urls "http://localhost:5080"
```
Then open **`http://localhost:5080`** in your browser.  
In `Development`, `DbSeeder` automatically seeds `CenterId = 1`, all 5 roles, 2 academic terms, groups, sessions, attendance, quizzes, installments, and demo accounts.

---

## 5. Demo Accounts (Development Only)

All seeded demo accounts use the password **`Demo@12345`**:

| Role | Email | Notes |
|---|---|---|
| **Admin** | `admin@smartcenter.local` | Full center access, settings, users, finance, audit log, backup |
| **Teacher 1** | `teacher1@smartcenter.local` | Math group, attendance, lectures, question bank, quizzes |
| **Teacher 2** | `teacher2@smartcenter.local` | Physics group |
| **Assistant** | `assistant1@smartcenter.local` | `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents` |
| **Parent 1** | `parent1@smartcenter.local` | Linked to `student1` & `student2` |
| **Parent 2** | `parent2@smartcenter.local` | Linked to `student3` (at-risk/overdue demo) & `student4` |
| **Student 1** | `student1@smartcenter.local` | Good standing (high attendance, graded homework/quiz, paid) |
| **Student 3** | `student3@smartcenter.local` | Struggling demo (absences, low quiz score, missed homework, overdue due) |

**Execution Mode:** Local / Self-hosted (`http://localhost:5080`) — see [Deployment Guide](docs/09-final/deployment-guide.md) for IIS / shared hosting instructions.

---

## 6. Running the Automated Test Suite

```powershell
dotnet test src/SmartCenter.sln
```

---

## 7. Repository & Documentation Structure

- **`src/`** — Full source code (`SmartCenter.DAL`, `SmartCenter.BLL`, `SmartCenter.Web`, `SmartCenter.Tests`)
- **`database/`** — Idempotent SQL script ([SmartCenterDb.sql](database/SmartCenterDb.sql)) & ERD diagrams ([database/README.md](database/README.md))
- **`docs/09-final/`** — [Project Documentation PDF](docs/09-final/Project-Documentation.pdf), [API Documentation](docs/09-final/API-Documentation.md), [Presentation PPTX](docs/09-final/Presentation.pptx), [Presentation PDF](docs/09-final/presentation.pdf), [User Manual](docs/09-final/user-manual.md), [Technical Docs](docs/09-final/technical-documentation.md), [DEPI Infographic](docs/09-final/infographic.png)
- **`docs/01-planning/` – `docs/08-testing/`** — Planning, Literature Review, SRS/Analysis, Architecture/ERD Design, UI/UX Mockups, and QA Reports
- **Contribution Guide:** [CONTRIBUTING.md](CONTRIBUTING.md)
