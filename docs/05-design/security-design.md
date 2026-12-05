# Security Design — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 3.2, 4.1–4.8, 7.5, 10.2, 10.5, 13.2), `docs/03-requirements/requirements-specification.md` (`FR1`–`FR4`, `FR50`, `FR54`, `NFR2`, `NFR3`, `NFR8`, `BR-04`, `BR-07`, `BR-11`, `BR-13`–`BR-16`)

---

## 1. Security Architecture Overview (`sec-01-auth-ownership`)

Because students are predominantly minors (`D-14`, `NFR3`), the platform enforces **defense-in-depth** across four layers:
1. **Transport & Form Protection:** HTTPS enforcement, Cookie Auth (`HttpOnly`, `Secure`), `[ValidateAntiForgeryToken]` on every `POST`, Post-Redirect-Get, and zero state-changing `GET` actions (`NFR2`, `Part 13.2`).
2. **Authentication & Account State (`BR-13`):** ASP.NET Core Identity with password hashing, temporary lockout on repeated failures (`NFR2`), and mandatory `IsActive == true` + `IsDeleted == false` verification at sign-in.
3. **Coarse-Grained RBAC & Assistant Permissions (`BR-14`):** `[Authorize(Roles = ...)]` using one centralized `RoleNames` constants class (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) plus per-assistant permission checks.
4. **Record-Level Ownership (`BR-04`, `BR-07`):** Every BLL service method reading or mutating a single record by ID invokes `IOwnershipService` **first** and returns `Forbidden` (`403`) or `NotFound` (`404`) before returning or modifying data.

![Security and Ownership Enforcement Flow](diagrams/sec-01-auth-ownership.png)

- **Mermaid Source:** [sec-01-auth-ownership.mmd](diagrams/sec-01-auth-ownership.mmd)
- **Vector SVG:** [sec-01-auth-ownership.svg](diagrams/sec-01-auth-ownership.svg)

---

## 2. Authentication & Session Design (`FR1`, `FR4`, `NFR2`)

- **Mechanism:** ASP.NET Core Identity Cookie Authentication (`D-04`).
- **Claims Issued at Sign-In (`ICurrentUserService`):** `NameIdentifier` (`UserId`), `Role` (`RoleName`), and linked profile IDs (`StudentId`, `ParentId`, `TeacherId`, `AssistantId`) so BLL services never access `HttpContext`.
- **Deactivated & Soft-Deleted Accounts (`BR-13`, `FR4`, `FR51`):**
  - Sign-in rejects users where `IsActive == false` or `IsDeleted == true` even with valid credentials (`UC-01` A2).
  - Soft-deleted students/users are excluded from active lists while preserving historical attendance, grades, and payments (`D-16`).
- **Password Reset (`FR1`, `US-58`):** Uses Identity time-limited reset tokens delivered via `IEmailSender` (`MailKit`). Forgot-password responses return a generic confirmation regardless of email existence to prevent user enumeration.
- **Lockout & Throttling (`NFR2`):** `CheckPasswordSignInAsync(..., lockoutOnFailure: true)` enforced via Identity `LockoutOptions` (exact failed-attempt threshold and lockout window configured via `Identity` options in `Program.cs`).
- **Anonymous Surface (`FR54`):** Public website routes (`Home`, `RegistrationRequest`, `Account/Login`, `ForgotPassword`, `ResetPassword`, error pages) use `[AllowAnonymous]` and expose zero private student, parent, or financial records.

---

## 3. Role Matrix & Record-Level Isolation (`D-03`, `BR-04`, `BR-07`, `BR-14`)

| Role | Controller Access (`[Authorize]`) | Record-Level Isolation (`IOwnershipService`) | Write Restrictions |
|---|---|---|---|
| **`Admin`** | Full center administration (`CenterId = 1`) | Center-wide (`CenterId = 1`) | Cannot hard-delete payments, grades, or attendance (`D-16`); critical edits audited (`BR-16`). |
| **`Teacher`** | Teaching, attendance, content, assessment, gradebook, group announcements, AI insights | **Own groups only** (`Group.TeacherId == currentTeacherId`, `BR-04`) | Cannot view/edit other teachers' groups, center finance, or published quizzes with attempts (`BR-18`). |
| **`Assistant`** | Operational modules (`Attendance`, `Payments`, `Students`, `Schedule`) | **Gated by `Admin`-configured flags** (`BR-14`, e.g., `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`) | Any disabled capability returns `403 Forbidden` at both controller/policy and service layers. |
| **`Student`** | Schedule, lectures, assignments, quizzes, grades, attendance, payments, AI study plan, feedback | **Own records & `Active` enrolled groups only** (`BR-04`) | Cannot view unenrolled groups' lectures/assignments or other students' submissions/results. |
| **`Parent`** | Parent dashboard, child progress, dues/online pay, receipts, progress PDF, notifications | **`ParentStudent`-linked children only** (`BR-04`, `NFR3`) | Strictly **read-only** on academic data (`D-03`); can initiate online payment for linked children only. |

---

## 4. Upload Security & Authorized File Serving (`BR-15`, `NFR2`, `Part 13.2`)

All uploads (`Center` logo, `Student` photos, Excel imports, `Lecture` files, `AssignmentSubmission` files) enforce `BR-15` via `UploadOptions` (bound from configuration):

1. **Storage Location:** Saved under `wwwroot/uploads/<type>/` (e.g., `lectures`, `submissions`, `photos`, `logos`), which is **git-ignored** (`.gitignore`, `Part 10.3`).
2. **Validation Before Disk Write:**
   - Validate file extension against an explicit config allowlist (reject executables/scripts).
   - Validate MIME `Content-Type` and file signature/header where applicable.
   - Enforce maximum file size (`MaxFileSizeBytes` from `UploadOptions`).
3. **Randomized Filenames:** Generate a `Guid`-based filename on disk; never trust the client-supplied filename for storage paths (preventing path traversal and overwrites).
4. **Authorized Serving (`BR-15`):**
   - **Private files** (`AssignmentSubmission` attachments) are **never** linked as raw static `wwwroot` paths for direct unauthenticated access; they are streamed through an authorized controller action that checks `IOwnershipService` (submitting `Student`, linked `Parent` if applicable, owning `Teacher`, or `Admin`).
   - **Group lectures** (`Lecture` files) are served only to `Admin`, the owning `Teacher`, or `Student`s with `EnrollmentStatus.Active` in the owning `Group` (`UC-07`, `BR-04`).

---

## 5. Financial & Webhook Security (`BR-08`, `BR-10`, `BR-11`, `NFR4`)

- **Paymob HMAC Verification (`BR-11`):** Incoming webhook `POST` payloads are verified using the configured `Paymob:HmacSecret` via `IPaymentGateway.VerifyWebhookSignature(...)` before touching any DB row. Invalid signatures return `401`/`403` with zero DB side effects (`UC-14` A1).
- **Idempotency (`BR-11`):** `ProviderTransactionId` has a filtered unique index in SQL Server; replaying an already-`Completed` webhook returns `200 OK` without double-crediting (`UC-14` A2).
- **Server-Side Balance & Concurrency (`BR-08`, `BR-10`):** Payment amounts are validated server-side (`0 < Amount <= Remaining`) inside explicit transactions protected by `RowVersion`.

---

## 6. Immutable Audit Trail (`FR50`, `BR-16`, `NFR8`)

`IAuditService` records immutable `AuditLog` entries inside the same `DbContext` transaction whenever any of the following occur:
- Grade creation or modification (`AssignmentSubmission.Score`, `AttemptAnswer.AwardedPoints`, manual `Grade`)
- Attendance edits (`UC-05` step 4)
- Offline or online `Payment` recording and `Refund` creation (`UC-13`, `UC-14`)
- User/student soft delete and restore (`FR51`, `US-22`)
- Admin database backup export (`UC-20`)

Captured fields: `UserId`, `Action`, `EntityName`, `EntityId`, `OldValue`, `NewValue`, UTC `Timestamp`, `IpAddress`. `AuditLog` records have no edit/delete endpoints.

---

## 7. Secrets Management (`Part 10.5`, `README.md`)

- **Committed Files:** Contain **zero** real passwords, connection strings, API keys, or HMAC secrets.
- **Local Development:** Stored exclusively in `dotnet user-secrets`.
- **Shared Hosting Deployment:** Configured via the host's environment/configuration panel.
- **Required Secret Key Names:**
  - `ConnectionStrings:DefaultConnection`
  - `Smtp:Host`, `Smtp:Port`, `Smtp:User`, `Smtp:Password`
  - `Paymob:ApiKey`, `Paymob:HmacSecret`
  - `AI:ApiKey` *(optional; `AI:Mode` defaults to `Local`)*
