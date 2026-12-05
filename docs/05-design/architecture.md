# Software Architecture — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 5, 7.5, 8, 10, 13), `CONTRIBUTING.md` (§4), `docs/03-requirements/requirements-specification.md` (`NFR1`–`NFR10`, `BR-01`–`BR-18`)

---

## 1. Architectural Style & Solution Structure

The platform uses a **single-center, 3-tier Layered ASP.NET Core MVC architecture** (`Web → BLL → DAL`) backed by SQL Server and Entity Framework Core (Code-First). The design extends the teammate's single-center baseline (`Part 5.1`) rather than rewriting it.

### 1.1 Logical Solution Layout (`Part 5.5`)

```text
src/
├─ <Solution>.sln
├─ <Project>.DAL/                 # Data Access Layer (EF Core + SQL Server)
│  ├─ Entities/                   # Baseline (Part 7.1) + Appendix C (Part 7.2) entities
│  ├─ Enums/                      # Single folder for all Part 7.3 enums (no upward deps)
│  ├─ Configurations/             # IEntityTypeConfiguration<T> (precision, indexes, Restrict FKs)
│  ├─ Data/                       # ApplicationDbContext (CenterId=1 override) & DbSeeder
│  └─ Migrations/                 # Baseline migration + T2.1 single Phase-2 migration
├─ <Project>.BLL/                 # Business Logic Layer (Services & Contracts)
│  ├─ Interfaces/                 # 9 shared cross-task interfaces (Part 5.4) + module service interfaces
│  ├─ Services/                   # Domain services, transactions, BR-01..BR-18 enforcement
│  ├─ Dtos/                       # Read projections, command DTOs, AI zero-PII payloads
│  └─ Common/                     # ServiceResult / ServiceResult<T>, PagedResult<T>, Options classes
├─ <Project>.Web/                 # Presentation Layer (ASP.NET Core MVC + Razor)
│  ├─ Controllers/                # ~31 thin plural controllers + JSON AJAX actions (Part 8)
│  ├─ ViewModels/                 # ThingFormViewModel, ThingListViewModel (DataAnnotations)
│  ├─ Views/                      # Razor views + T1.5 Shared RTL/LTR UI Kit
│  ├─ Resources/                  # SharedResource.ar.resx (default RTL) & .en.resx (LTR)
│  ├─ Helpers/                    # Shared Cairo time formatter, EGP money formatter, enum localizer
│  ├─ Constants/                  # RoleNames, UploadCategories, PolicyNames
│  ├─ wwwroot/                    # Static assets + git-ignored wwwroot/uploads/<type>/
│  └─ Program.cs                  # DI registration, Identity, Localization, Security middleware
└─ <Project>.Tests/               # xUnit + Moq/NSubstitute + EF Core InMemory/SQLite tests
```

> **Note:** Exact `<Solution>` and `<Project>` prefixes must match the imported baseline in `src/` (`Part 5.5`).

---

## 2. Layering & Dependency Rules (`Part 13.1`)

```text
Views         ──► ViewModels, Dtos, Helpers, Constants
Controllers   ──► Service INTERFACES (BLL), ViewModels, Dtos, Constants
Services (BLL)──► DbContext / Entities / Enums (DAL), other Service INTERFACES, Dtos, ICurrentUserService
Entities/Enums──► (nothing — zero upward dependencies)
```

### Explicitly Forbidden Dependencies
- `Controllers` and `Views` must **never** reference `DbContext`, EF Core (`Microsoft.EntityFrameworkCore`), or contain business rules (`BR-xx`).
- `Views` must **never** bind directly to DAL `Entities`; they use `ViewModels` or `Dtos`.
- `BLL Services` must **never** depend on `IActionResult`, `ViewBag`/`ViewData`, or `HttpContext` (user identity/claims flow exclusively through `ICurrentUserService`).
- Statuses and types must **never** be stored or compared as free-text string literals; always use `DAL/Enums`.
- Blocking async calls (`.Result`, `.Wait()`) are **forbidden** everywhere.

---

## 3. Dependency Injection & Cross-Cutting Patterns (`Part 13.2`)

### 3.1 Service Lifetimes (`Program.cs`)

| Component | Lifetime | Reason |
|---|---|---|
| `ApplicationDbContext` | **Scoped** | Shared per HTTP request so use-case services, `IAuditService`, and `INotificationService` participate in a single unit of work / transaction (`Part 13.2`). |
| `ICurrentUserService` | **Scoped** | Reads `IHttpContextAccessor.HttpContext?.User` claims (`UserId`, `RoleName`, `StudentId`/`ParentId`/`TeacherId`) once per request. |
| Domain BLL Services (`I*Service`, `IConflictChecker`, `IOwnershipService`, `IAuditService`, `INotificationService`) | **Scoped** | Share the request's `ApplicationDbContext`. |
| `IPdfService`, `IPaymentGateway`, `IEmailSender`, `IAiService` | **Scoped** *(or Transient for stateless adapters; `IAiService` is Scoped when logging to `AiRequestLog` via `DbContext`)* | `IAiService` factory/decorator selects `Local` vs `Advanced` provider via `IOptions<AiOptions>` and writes `AiRequestLog`. |
| `HttpClient` for `Paymob` & `Gemini` (`Advanced` AI) | **Typed/Named `IHttpClientFactory`** | Prevents socket exhaustion on shared hosting. |
| Options (`SmtpOptions`, `UploadOptions`, `AiOptions`, `PaymobOptions`) | **Singleton (`IOptions<T>`)** | Strongly typed configuration bound from `appsettings.json` + `dotnet user-secrets` (`Part 13.2`). |

### 3.2 Request, Transaction & Error-Handling Pipeline

1. **Input Validation (3 layers):** ViewModel `DataAnnotations` → BLL server-side rules (`BR-01`–`BR-18`) → SQL Server constraints (`FK`, `Unique`, `decimal(18,2)`, `RowVersion`).
2. **Expected Failures (`ServiceResult` / `ServiceResult<T>`):** Business/validation/authorization/concurrency failures return a structured `ServiceResult` with a failure kind mapped in controllers per `Part 13.3`:
   - `NotFound` → `404` error view
   - `Forbidden` → `403` error view
   - `Validation` → re-render form with localized error message
   - `Conflict` (`DbUpdateConcurrencyException` on `RowVersion`) → redirect/return with localized reload prompt
3. **Single-Commit Transactions:**
   - Multi-table mutations (e.g., `Enrollment` + `WaitlistEntry`, `Payment` + `Installment` + `Subscription` + `AuditLog` + `Notification`, `QuizAttempt` submit + `AttemptAnswer` scoring) open an explicit `IDbContextTransaction` inside the BLL service.
   - `IAuditService` and `INotificationService` call `DbContext.Add(...)` **only** and **never** call `SaveChangesAsync()`. The calling BLL service commits once via `await _db.SaveChangesAsync()` and commits the transaction.
   - Non-critical external side effects (e.g., SMTP email dispatch via `IEmailSender`) execute **after** DB commit or inside a logged non-throwing block (`UC-05` A2) so transient SMTP failure never rolls back attendance or payments.
4. **Query Performance (`NFR1`, `Part 13.2`):**
   - Read queries use `.AsNoTracking()` with `.Select(...)` projections directly into DTOs/ViewModels.
   - Lazy loading is disabled; `.Include(...)` is used only when entity graph mutation is required.
   - All list endpoints return `PagedResult<T>` with **default page size = 10** and **max page size = 50**.
5. **Time & Money Formatting (`D-11`, `D-17`, `Part 13.2`):**
   - All `DateTime` / `DateTimeOffset` values are persisted in **UTC** (`DateTime.UtcNow`) and converted to **Cairo time** (`Africa/Cairo` / `Egypt Standard Time`) via one shared formatting helper.
   - All monetary values use `decimal(18,2)` and render using one shared currency helper configured by `Center.CurrencyLabel` (default `EGP`).
6. **GET/POST Discipline (`Part 13.2`):**
   - Every state-changing action is `POST` with `[ValidateAntiForgeryToken]` and follows **Post-Redirect-Get (PRG)** (except explicit AJAX JSON endpoints such as QR check-in and quiz autosave, which also validate anti-forgery tokens).
   - No `GET` action mutates domain data. *(Note: On-request overdue evaluation per `BR-12` runs idempotently when finance/dashboard views or finance services trigger it via the service layer.)*

---

## 4. Shared BLL Service Contracts (`Part 5.4`)

`Part 5.4` establishes **9 shared BLL interfaces** as the **only legal cross-task contract**. Modules needing another task's functionality depend strictly on these interfaces (and may use temporary `// TODO(Tx.y): replace stub` implementations inside their own files during parallel Phase 2 development).

| Interface | Owner Task(s) | Responsibility & Core Contract Methods | Primary Consumers |
|---|---|---|---|
| **`ICurrentUserService`** | `T2.1` | Exposes authenticated identity claims (`UserId`, `RoleName`, `IsAuthenticated`, `StudentId?`, `ParentId?`, `TeacherId?`, `AssistantId?`) without exposing `HttpContext` to BLL. | All BLL services (`T2.1`–`T3.3`) |
| **`IOwnershipService`** | `T2.1` | Central record-level authorization (`BR-04`, `BR-07`): checks `CanAccessStudentAsync`, `CanAccessGroupAsync`, `CanAccessSessionAsync`, `CanAccessAssignmentAsync`, `CanAccessSubmissionAsync`, `CanAccessQuizAsync`, `CanAccessSubscriptionAsync`, `CanAccessPaymentAsync`, and `HasAssistantPermissionAsync`. | `T2.2`, `T2.3`, `T2.4`, `T2.5`, `T3.1`, `T3.2`, `T3.3` |
| **`IAuditService`** | `T2.1` | Stages immutable `AuditLog` entries (`LogAsync(action, entityName, entityId, oldValue, newValue)`) on the shared `DbContext` **without** calling `SaveChangesAsync()` (`BR-16`). | `T2.1` (users/soft delete), `T2.3` (attendance/assignment grades), `T2.4` (quiz/manual grades), `T2.5` (payments/refunds), `T3.1` (online payments), `T3.2` (backup) |
| **`INotificationService`** | `T2.1` (base) / `T3.1` (full) | Stages in-app `Notification` rows on the shared `DbContext` **without** calling `SaveChangesAsync()`, coordinates Part 4.9 domain triggers, dispatches emails via `IEmailSender` post-commit, and builds `wa.me` prefilled links (`FR39`). | `T2.2` (sessions), `T2.3` (absence/lectures/assignments/grades), `T2.4` (quiz publish/results), `T2.5` (payments/overdue), `T3.1` (announcements), `T3.3` (high-risk alerts) |
| **`IEmailSender`** | `T3.1` | Sends SMTP email messages via `MailKit` (`SendAsync(toEmail, subject, htmlBody)`) using `SmtpOptions`. | `T2.1` (password reset, registration decisions), `T3.1` (`INotificationService` delivery) |
| **`IConflictChecker`** | `T2.2` | Detects scheduling overlaps (`BR-02`) across `GroupSchedule` and `Session` rows for `Teacher`, `Room`, and `Student` (`HasScheduleConflictAsync`, `HasSessionConflictAsync`, `HasStudentConflictAsync`), returning structured conflict details. | `T2.2` (group schedules, enrollments, waitlist promotion, session reschedule/makeup) |
| **`IPdfService`** | `T2.1` (interface) / `T2.5` (receipts) / `T3.2` (reports) | Generates `byte[]` PDFs using `QuestPDF` Community: `GeneratePaymentReceiptAsync(paymentId)` (`T2.5`), `GenerateStudentProgressReportAsync(studentId)` (`T3.2`), and tabular export PDFs (`T3.2`). | `T2.5`, `T3.1`, `T3.2` |
| **`IPaymentGateway`** | `T2.1` (interface) / `T3.1` (adapters) | Abstracts Paymob Sandbox & Mock payment adapters: `CreatePaymentIntentAsync(request)`, `VerifyWebhookSignature(payload, hmacHeader)`, `ParseWebhook(payload)`, `QueryTransactionStatusAsync(providerTxId)` (`BR-11`, `D-07`). | `T3.1` |
| **`IAiService`** | `T2.1` (stub) / `T3.3` (impl) | `ComputeRiskAsync(studentId)`, `SummarizeLectureAsync(text)`, `GenerateQuestionsAsync(text, count, topicId)`, `BuildStudyPlanAsync(studentId)` (`Part 5.6`, `Part 6`). | `T2.3` (lecture summary button), `T2.4` (question generator button), `T3.2` (dashboard risk summary), `T3.3` (`AiInsights`) |

### 4.1 Internal JSON Endpoints (`Part 5.3`, `Part 8`)

Internal AJAX calls live in normal MVC controllers and return `JsonResult` (with `[ValidateAntiForgeryToken]` on mutations):
- `POST /Attendance/QrCheckIn` — idempotent browser-camera QR check-in (`BR-03`, `FR17`)
- `POST /Quizzes/Autosave` — periodic/on-change quiz answer persistence with server deadline enforcement (`BR-05`, `FR25`)
- `GET /Notifications/UnreadCount` & `POST /Notifications/MarkRead` — navbar notification bell state (`FR36`)

---

## 5. Component Diagram (`comp-01-architecture`)

![Component Architecture Diagram](diagrams/comp-01-architecture.png)

- **Mermaid Source:** [comp-01-architecture.mmd](diagrams/comp-01-architecture.mmd)
- **Vector SVG:** [comp-01-architecture.svg](diagrams/comp-01-architecture.svg)

The component diagram enforces `Part 13.1`:
- **`<Project>.Web`** contains MVC Controllers, ViewModels, Razor Views (T1.5 RTL UI Kit), Helpers, Constants, and `.ar.resx`/`.en.resx` Resources.
- **`<Project>.BLL`** encapsulates domain services, the 9 shared interfaces (`Part 5.4`), `Local`/`Advanced` AI providers, Paymob/Mock gateway adapters, `QuestPDF`/`ClosedXML`/`QRCoder`/`MailKit` integrations, and DTOs.
- **`<Project>.DAL`** isolates `ApplicationDbContext`, entities, the 22 `Enums`, EF Core configurations, migrations, and `DbSeeder`.

---

## 6. Deployment Diagram (`dep-01-shared-hosting`)

![Shared Hosting Deployment Diagram](diagrams/dep-01-shared-hosting.png)

- **Mermaid Source:** [dep-01-shared-hosting.mmd](diagrams/dep-01-shared-hosting.mmd)
- **Vector SVG:** [dep-01-shared-hosting.svg](diagrams/dep-01-shared-hosting.svg)

### Hosting Topology & Constraints (`Part 5.7`, `D-10`)
- **Client Tier:** Desktop/tablet/mobile browsers (Chrome, Edge) rendering Bootstrap 5 RTL/LTR, running the Vanilla JS QR camera scanner (`UC-06`) and quiz countdown/autosave client (`UC-11`).
- **Application Host:** Standard **ASP.NET shared hosting (IIS / Kestrel out-of-process or in-process)** deployed manually via FTP / Web Deploy (no Docker, no CI/CD server).
- **Local File Storage:** Uploaded lectures, assignment submissions, student photos, and center logos reside on local host disk under `wwwroot/uploads/<type>/` (git-ignored, `BR-15`).
- **Database Tier:** SQL Server instance (shared host SQL Server in demo/deployment; local SQL Server per developer synced via EF Core migrations + `DbSeeder` during development, `Part 10.4`).
- **No Always-On Worker:** Scheduled behaviors (overdue balance detection `BR-12`) run idempotently **on request** rather than relying on background daemons that shared hosts recycle.
- **External Demo Services (HTTPS / SMTP):**
  - **SMTP Server (`MailKit`):** Free/demo SMTP relay (e.g., Gmail App Password) configured via `dotnet user-secrets` / host config panel.
  - **Paymob Sandbox:** Test checkout & HMAC-signed webhooks (`Mock` adapter runs 100% locally if offline).
  - **Optional LLM API (Gemini):** Off by default (`AI:Mode = Local`); receives zero PII and falls back automatically to `Local` (`BR-17`).
