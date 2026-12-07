# Smart Educational Center Management Platform

> **DEPI Graduation Project — Full Stack .NET Track**  
> *"The complete operating system for the Egyptian tutoring center: management + teaching tools + parent follow-up + transparent AI early warning."*

---

## 1. Overview & Key Capabilities

**Smart Educational Center Management Platform** is an Arabic-first (RTL default) and English (LTR) ASP.NET Core MVC web application built to run a single Egyptian tutoring center (*Center*) end-to-end:

- **5 Role-Based Portals:** `Admin`, `Teacher`, `Assistant` (configurable permissions), `Student`, and `Parent` (read-only child progress + online dues payment).
- **Academic & Scheduling Engine:** Terms, courses, rooms, groups with capacity & waitlists, weekly schedules with automatic session generation, and `IConflictChecker` (teacher/room/student overlap prevention).
- **Attendance & Learning Loop:** Manual + browser-camera QR check-in, automatic parent absence alerts, group-scoped lectures, assignments with `IsLate` tracking, topic-tagged question bank, timed online quizzes (autosave + auto-submit + auto/manual grading), analytics, and gradebook.
- **Finance & Online Payments:** Monthly/term/per-session plans, discounts/scholarships, installments, cash/transfer/wallet payments, QuestPDF receipts, expenses & P&L, teacher revenue-share payouts, and Paymob Sandbox + offline Mock payment gateway with HMAC-verified idempotent webhooks.
- **Communication & Reporting:** In-app notifications, MailKit SMTP email, announcements, one-click `wa.me` WhatsApp links, student feedback survey, role dashboards, PDF/Excel report exports, parent progress report PDF, public website, and admin backup export.
- **Offline-First Explainable AI (`IAiService`):** Default `Local` mode (zero API key, zero internet, zero PII sent externally) computes an explainable 0–100 `Risk Score` with reasons, extractive lecture summaries, draft MCQ/True-False questions, and weak-topic study plans, with optional `Advanced` (Gemini) fallback.

---

## 2. System Requirements

- **.NET SDK:** `.NET 10.0 SDK` (`10.0.x` or later)
- **Database:** Microsoft SQL Server (`LocalDB` `(localdb)\MSSQLLocalDB` for local dev, or SQL Server 2019+/Express)
- **EF Core CLI:** `dotnet-ef` (`dotnet tool install --global dotnet-ef`)
- **Browser:** Modern Microsoft Edge or Google Chrome (for RTL/LTR UI and browser-camera QR scanning)

---

## 3. Installation & Quick Start (Local Demo)

### Step 1: Clone the Repository
```powershell
git clone https://github.com/madonapaules-boop/Smart_Educational_Center.git
cd Smart_Educational_Center
```

### Step 2: Restore, Build & Apply Database Migrations
```powershell
dotnet restore src/SmartCenter.sln
dotnet build src/SmartCenter.sln --no-restore
dotnet ef migrations add SchemaV1 --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
dotnet ef database update --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
```
*(If a migration already exists in `src/SmartCenter.DAL/Migrations/`, skip `migrations add` and run `dotnet ef database update` directly.)*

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
dotnet run --project src/SmartCenter.Web
```
In `Development`, `DbSeeder` automatically seeds `CenterId = 1`, all 5 roles, 2 academic terms, groups, sessions, attendance, quizzes, installments, and demo accounts.

---

## 4. Demo Accounts (Development Only)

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

**Hosted Demo Link:** *[Pending shared host deployment — see [Deployment Guide](docs/09-final/deployment-guide.md)]*

---

## 5. Running the Automated Test Suite

```powershell
dotnet test src/SmartCenter.sln
```

---

## 6. Documentation & Repository Structure

- **Final Delivery Package:** [docs/09-final/](docs/09-final/README.md) ([User Manual](docs/09-final/user-manual.md), [Technical Docs](docs/09-final/technical-documentation.md), [Deployment Guide](docs/09-final/deployment-guide.md), [Presentation PDF](docs/09-final/presentation.pdf), [DEPI Infographic](docs/09-final/infographic.png))
- **Planning & Literature Review (`T1.1`):** [docs/01-planning/](docs/01-planning/), [docs/02-literature-review.md](docs/02-literature-review.md)
- **Requirements, Analysis & Design (`T1.2`–`T1.4`):** [docs/03-requirements/](docs/03-requirements/), [docs/04-analysis/](docs/04-analysis/), [docs/05-design/](docs/05-design/)
- **UI/UX & QA (`T1.5`, `T3.4`):** [docs/06-ui-ux/](docs/06-ui-ux/), [docs/08-testing/](docs/08-testing/README.md)
- **Contribution Guide:** [CONTRIBUTING.md](CONTRIBUTING.md)
