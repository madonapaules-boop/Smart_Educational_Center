# Technical Documentation — Smart Educational Center Management Platform

> **Task:** `T3.5` — Final Documentation and Delivery  
> **Stack:** ASP.NET Core MVC (.NET 10), Entity Framework Core, SQL Server, ASP.NET Core Identity, Bootstrap 5 RTL/LTR, MailKit, QuestPDF Community, ClosedXML, QRCoder, xUnit.

---

## 1. Architecture Overview (3-Tier MVC)

```text
SmartCenter.Web   ──► Controllers, ViewModels, Razor Views, Helpers, Constants, Resources (.ar/.en)
        │              (Depends on BLL Interfaces, DTOs, Constants — NEVER DbContext)
        ▼
SmartCenter.BLL   ──► Interfaces (Part 5.4), Services (BR-01..BR-18), DTOs, Common, AI & Payment Adapters
        │              (Depends on DAL Entities/Enums/DbContext — NEVER HttpContext/ViewBag/IActionResult)
        ▼
SmartCenter.DAL   ──► Entities, Enums (24 enums), ApplicationDbContext, Migrations, DbSeeder
```

### Shared Cross-Task Interfaces (`SmartCenter.BLL/Interfaces/SharedContracts.cs`)
- `ICurrentUserService` (`CurrentUserService`): Extracts `UserId`, `Email`, `RoleName`, `StudentId`, `ParentId`, `TeacherId`, `AssistantId` from claims.
- `IOwnershipService` (`OwnershipService`): Central `BR-04` / `BR-07` / `BR-14` record-level authorization (`CanAccessStudentAsync`, `CanAccessGroupAsync`, `CanAccessSessionAsync`, `CanAccessAssignmentAsync`, `CanAccessSubmissionAsync`, `CanAccessQuizAsync`, `CanAccessSubscriptionAsync`, `CanAccessPaymentAsync`, `HasAssistantPermissionAsync`).
- `IAuditService` (`AuditService`): Stages `AuditLog` entries on the scoped `ApplicationDbContext` without calling `SaveChangesAsync()`.
- `INotificationService` (`NotificationService`): Stages in-app `Notification` rows, dispatches SMTP emails via `IEmailSender`, and builds `wa.me` links.
- `IConflictChecker` (`ConflictChecker`): Detects Teacher, Room, and Student schedule/session overlaps (`BR-02`).
- `IPdfService` (`PdfService`): Generates Payment Receipts, Financial/Attendance/Performance Reports, and Parent Student Progress Reports via QuestPDF Community.
- `IPaymentGateway` (`ConfigurablePaymentGateway` → `MockPaymentGateway` / `PaymobPaymentGateway`): Online checkout & HMAC webhook verification.
- `IAiService` (`AiService` → `LocalAiProvider` / `GeminiAiProvider`): Risk Score, Lecture Summarizer, Draft Question Generator, Study Plan.
- `IEmailSender` (`MailKitEmailSender`): SMTP delivery via MailKit.

---

## 2. Data Model & Conventions (`SmartCenter.DAL`)

- **Single-Center Strategy (`D-01`, `D-02`):** `CenterId` is retained on `CenterScopedEntity` and `ApplicationUser` and enforced to `1` inside `ApplicationDbContext.ApplyConventions()` (`SaveChanges` / `SaveChangesAsync`).
- **Timestamps (`D-17`):** Stored in UTC (`DateTime.UtcNow`); formatted in Cairo time (`Egypt Standard Time` / `Africa/Cairo`) via `CairoTimeHelper` / `CairoTimeConverter`.
- **Money (`BR-08`):** `decimal(18,2)` enforced globally in `OnModelCreating`.
- **Concurrency (`BR-10`):** `[Timestamp] byte[] RowVersion` on `Payment`, `Grade`, `QuizAttempt`, `AssignmentSubmission`, and `Subscription`.
- **Referential Integrity (`Part 7.4`):** `DeleteBehavior.Restrict` on all foreign keys; unique indexes on `(StudentId, SessionId)` (`Attendance`), `(ParentId, StudentId)` (`ParentStudent`), `(QuizId, StudentId, AttemptNumber)` (`QuizAttempt`), `(AssignmentId, StudentId)` (`AssignmentSubmission`), filtered unique indexes on `Payment.ReceiptNumber` & `Payment.ProviderTransactionId`.

---

## 3. Internal JSON & Webhook Endpoints

| Endpoint | Method | Auth / Anti-Forgery | Request Payload | Response Payload |
|---|---|---|---|---|
| `/Attendance/QrCheckIn` | `POST` | `[Authorize]` (`Admin`, `Teacher`, `Assistant` w/ `CanTakeAttendance`) + `[ValidateAntiForgeryToken]` | `{ "sessionId": 12, "qrToken": "..." }` | `200`: `{ "status": "CheckedIn" \| "AlreadyCheckedIn", "studentName": "...", "existingStatus": "Present", "timestamp": "...", "message": "..." }` (`400`/`403`/`404` on invalid/unauthorized) |
| `/Quizzes/Autosave` | `POST` | `[Authorize(Roles = "Student")]` + `[ValidateAntiForgeryToken]` | `AttemptAutosaveDto` (`attemptId`, `questionId`, `selectedOptionId?`, `textAnswer?`) | `200`: `AttemptAutosaveResultDto` (`saved`, `savedAtUtc`, `remainingSeconds`, `autoSubmitted`) |
| `/Notifications/UnreadCount` | `GET` | `[Authorize]` | Query: none | `200`: `{ "count": 3 }` |
| `/AiInsights/SummarizeLecture` | `POST` | `[Authorize]` (`Admin`, `Teacher`) + `[ValidateAntiForgeryToken]` | `{ "lectureId": 5, "text": "..." }` | `200`: `{ "summary": "...", "keyTerms": ["..."], "mode": "Local" \| "Advanced" }` |
| `/PaymentWebhook/Paymob` | `POST` | `[AllowAnonymous]`, `[IgnoreAntiforgeryToken]`, **HMAC-SHA512 verified** (`?hmac=...` or `X-Paymob-Hmac`) | Paymob JSON `{ "obj": { ... } }` | `200`: `{ "paymentId": 7, "status": "processed" }` (`401` on invalid HMAC; idempotent on replay) |

---

## 4. Configuration & Secrets

All sensitive values are stored via `dotnet user-secrets` locally and the hosting configuration panel in production (never committed to git):

| Section / Key | Purpose | Default in `appsettings.json` |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string | LocalDB placeholder |
| `AI:Mode` | `Local` (offline) or `Advanced` (LLM) | `Local` |
| `AI:Provider` | LLM provider name when `Advanced` | `Gemini` |
| `AI:ApiKey` | Optional Gemini API key (user-secrets) | *(unset)* |
| `AI:AttendanceWindowSessions` | Lookback window `N` for Risk Score | `8` |
| `Smtp:Host`, `Port`, `User`, `Password`, `FromName`, `FromEmail`, `UseSsl` | MailKit SMTP settings (user-secrets) | *(empty Host skips network send safely)* |
| `Paymob:UseMock` | `true` uses offline `MockPaymentGateway`; `false` uses Paymob Sandbox | `true` |
| `Paymob:ApiKey`, `HmacSecret`, `IntegrationId`, `IframeId` | Paymob Sandbox credentials (user-secrets) | *(unset)* |
| `UploadOptions:MaxFileSizeBytes`, `AllowedImageExtensions`, `AllowedDocumentExtensions` | Upload validation (`BR-15`) | `10 MB` (`10485760`) |

---

## 5. AI Layer (`Local` vs `Advanced` Modes)

1. **`LocalAiProvider` (Default, Offline, Zero API Key):**
   - **Risk Score (`0–100`):** Weighted sum across Attendance (`30`), Grade Trend (`30`), Missed Assignments (`20`), and Overdue Payments (`20`), returning `Low (< 35)`, `Medium (35–64)`, `High (>= 65)`, or `"Not enough data"` (`Score = null`) when data is insufficient, with explainable reason strings saved in `StudentRiskSnapshot`.
   - **Lecture Summarizer:** Extractive sentence scoring using Arabic & English stop-word filtering + key-term extraction.
   - **Question Generator:** Key-term masking (`MCQ` with 3 distractors) and `TrueFalse` drafts requiring explicit teacher review before saving.
   - **Study Plan:** Weakest-to-strongest `Topic` prioritization with suggested weekly hours.
2. **`GeminiAiProvider` (`Advanced` Mode, Optional):**
   - Activated only when `AI:Mode = Advanced` and `AI:ApiKey` is configured.
   - Enforces **Zero Student PII** (`BR-17`, `NFR9`): only lecture text or anonymized numeric metrics are transmitted.
   - Automatically falls back to `LocalAiProvider` on any error/timeout/rate limit and logs execution in `AiRequestLog`.
