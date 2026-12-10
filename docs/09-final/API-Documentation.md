# API & Endpoints Documentation — Smart Educational Center Management Platform

> **Track:** DEPI — Full Stack .NET  
> **Architecture:** ASP.NET Core MVC (.NET 10) with Cookie Authentication, Anti-Forgery Protection, JSON AJAX APIs, File/PDF/Excel Streams, and Idempotent Payment Webhooks.

---

## 1. Authentication, Authorization & Security Conventions

1. **Session / Cookie Authentication:**  
   All protected endpoints authenticate via ASP.NET Core Identity cookies issued on `POST /Account/Login` and enriched by `AppClaimsPrincipalFactory` (`UserId`, `Email`, `Role`, `sc:full_name`, `sc:student_id`, `sc:parent_id`, `sc:teacher_id`, `sc:assistant_id`).
2. **Role & Policy Enforcement:**  
   - **Roles:** `Admin`, `Teacher`, `Assistant`, `Student`, `Parent`.
   - **Assistant Permissions (Policies):** `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`, `CanViewReports`, `CanManageSchedules`, `CanManageContent`.
   - **Record-Level Ownership (`IOwnershipService`):** Every teacher, student, and parent access check verifies ownership (`Parent -> Linked Student`, `Teacher -> Assigned Group`).
3. **CSRF / Anti-Forgery:**  
   Every `POST` action except `[AllowAnonymous]` external webhooks requires `[ValidateAntiForgeryToken]` via form field `__RequestVerificationToken` or HTTP header `RequestVerificationToken`.
4. **Timezone & Currency:**  
   Timestamps are persisted in UTC and formatted in Cairo local time (`Africa/Cairo`); monetary amounts use `decimal(18,2)`.

---

## 2. Internal JSON & AJAX Endpoints

### 2.1 QR Code Attendance Check-In
Marks a student present for a specific class session from the browser QR scanner.

- **Method & Route:** `POST /Attendance/QrCheckIn`
- **Authorization:** `[Authorize]` (`Admin`, `Teacher`, or `Assistant` with `CanTakeAttendance`)
- **Headers:** `Content-Type: application/json`, `RequestVerificationToken: <anti-forgery-token>`
- **Request Body (`QrCheckInRequestViewModel`):**
  ```json
  {
    "sessionId": 12,
    "qrToken": "SC-STU-0005-9F2A1C"
  }
  ```
- **Responses:**
  - `200 OK` (New check-in or idempotent re-scan):
    ```json
    {
      "status": "CheckedIn",
      "studentName": "Omar Khaled Hassan",
      "existingStatus": "Present",
      "timestamp": "2026-12-08 18:05",
      "message": "Checked in successfully."
    }
    ```
  - `400 Bad Request`: `{ "status": "InvalidQr" | "Error", "message": "..." }`
  - `403 Forbidden`: `{ "status": "Forbidden", "message": "..." }`
  - `404 Not Found`: `{ "status": "NotFound", "message": "..." }`

---

### 2.2 Timed Quiz Answer Autosave
Saves a student's selected option or written response asynchronously during a live timed quiz attempt.

- **Method & Route:** `POST /Quizzes/Autosave`
- **Authorization:** `[Authorize(Roles = "Student")]` + ownership check on `attemptId`
- **Headers:** `Content-Type: application/json`, `RequestVerificationToken: <anti-forgery-token>`
- **Request Body (`AttemptAutosaveDto`):**
  ```json
  {
    "attemptId": 42,
    "questionId": 108,
    "selectedOptionId": 315,
    "textAnswer": null
  }
  ```
- **Responses:**
  - `200 OK` (`AttemptAutosaveResultDto`):
    ```json
    {
      "saved": true,
      "savedAtUtc": "2026-12-08T16:14:22Z",
      "remainingSeconds": 740,
      "autoSubmitted": false
    }
    ```
  - `400 Bad Request` / `403 Forbidden` / `404 Not Found` on expired, closed, or unauthorized attempt.

---

### 2.3 Live Notifications Feed & Unread Counter
Polled by the topbar notification bell to update the unread badge count and render the top 5 unread items in the dropdown without full page reloads.

- **Method & Route:** `GET /Notifications/UnreadCount`
- **Authorization:** `[Authorize]`
- **Response (`200 OK`):**
  ```json
  {
    "count": 2,
    "items": [
      {
        "id": 14,
        "title": "Enrolled in Group",
        "message": "You have been enrolled in Chemistry - Mon & Wed.",
        "linkUrl": "/Notifications",
        "createdAt": "2026-12-08 20:47"
      }
    ]
  }
  ```

---

### 2.4 Mark Single Notification as Read
Marks a notification owned by the signed-in user as read. Supports both AJAX JSON mode and standard form POST redirects.

- **Method & Route:** `POST /Notifications/MarkRead?id={id}`
- **Authorization:** `[Authorize]`
- **Headers (AJAX):** `X-Requested-With: XMLHttpRequest`, `RequestVerificationToken: <anti-forgery-token>`
- **Response (`200 OK` when AJAX):**
  ```json
  {
    "count": 1
  }
  ```
  *(Redirects to `GET /Notifications` when invoked via standard HTML form post.)*

---

### 2.5 Mark All Notifications as Read
Marks every unread notification belonging to the current user as read.

- **Method & Route:** `POST /Notifications/MarkAllRead`
- **Authorization:** `[Authorize]`
- **Headers (AJAX):** `X-Requested-With: XMLHttpRequest`, `RequestVerificationToken: <anti-forgery-token>`
- **Response (`200 OK` when AJAX):**
  ```json
  {
    "count": 0
  }
  ```

---

### 2.6 AI Lecture Summarizer
Generates an extractive (or Gemini `Advanced` with automatic `Local` fallback) summary and extracted key terms for a lecture.

- **Method & Route:** `POST /AiInsights/SummarizeLecture`
- **Authorization:** `[Authorize(Roles = "Admin,Teacher")]`
- **Headers:** `Content-Type: application/json`, `RequestVerificationToken: <anti-forgery-token>`
- **Request Body (`LectureSummarizeRequestDto`):**
  ```json
  {
    "lectureId": 5,
    "text": "Full lecture notes or transcript text..."
  }
  ```
- **Response (`200 OK`):**
  ```json
  {
    "summary": "Key concepts covered in differentiation rules...",
    "keyTerms": ["Derivative", "Chain Rule", "Tangent Slope"],
    "mode": "Local"
  }
  ```

---

## 3. Payment Gateway & Webhook Endpoints

### 3.1 Paymob / Mock Payment Webhook (Idempotent)
Receives payment settlement callbacks, validates the HMAC-SHA512 signature (`?hmac=...` query string or `X-Paymob-Hmac` header), records the payment against the subscription/installment, generates a receipt number, and triggers parent notifications. Replaying the same `providerTransactionId` is idempotent and does **not** double-credit.

- **Method & Route:** `POST /PaymentWebhook/Paymob`
- **Authorization:** `[AllowAnonymous]`, `[IgnoreAntiforgeryToken]`, **HMAC-SHA512 Verified**
- **Request Body:**
  ```json
  {
    "providerTransactionId": "MOCK-TX-20261208-001",
    "isPaid": true,
    "amount": 400.00
  }
  ```
  *(Also accepts full Paymob Sandbox `{ "obj": { "id": ..., "success": true, "amount_cents": 40000, ... } }` payloads.)*
- **Responses:**
  - `200 OK`: `{ "paymentId": 7, "status": "processed" }`
  - `401 Unauthorized`: Invalid or missing HMAC signature
  - `400 Bad Request` / `404 Not Found`: Unknown transaction or malformed payload

### 3.2 Offline Mock Checkout Flow (Development / Demo)
| Method | Route | Role | Purpose |
|---|---|---|---|
| `GET` | `/PaymentWebhook/MockCheckout` | `Admin`, `Parent`, `Student` | Displays simulated card/wallet checkout screen (`txId`, `subscriptionId`, `amount`, `returnUrl`) |
| `POST` | `/PaymentWebhook/MockComplete` | `Admin`, `Parent`, `Student` | Computes HMAC signature locally and calls `ProcessWebhookAsync(payload, hmac)` |
| `GET` | `/PaymentWebhook/Return` | `[AllowAnonymous]` | Displays final online payment result screen after gateway redirect |

---

## 4. MVC Modules & Endpoint Directory

### 4.1 Public Portal & Registration (`[AllowAnonymous]`)
| Method | Endpoint | Description |
|---|---|---|
| `GET` | `/` (`Home/Index`) | Frosted 4-role portal selector (`Student`, `Teacher`, `Assistant`, `Parent`) + center overview & featured courses |
| `GET` | `/Home/Courses` | Public courses catalog |
| `GET` | `/Home/Teachers` | Center teachers directory |
| `GET` | `/Home/Schedule` | Public weekly schedule |
| `GET` | `/Home/Contact` | Center contact details & branches |
| `GET` / `POST` | `/Home/Register?role={Role}` | Public registration request pre-selected by role |
| `POST` | `/Culture/SetCulture` | Switches `ar-EG` (RTL) / `en-US` (LTR) culture cookie |

### 4.2 Authentication & Administration
| Controller | Key Endpoints | Roles / Policies |
|---|---|---|
| `AccountController` | `GET/POST /Account/Login`, `POST /Account/Logout`, `GET/POST /Account/ForgotPassword`, `GET/POST /Account/ResetPassword`, `GET/POST /Account/Profile`, `GET /Account/AccessDenied` | `[AllowAnonymous]` for Login/Reset; `[Authorize]` for Logout/Profile |
| `DashboardController` | `GET /Dashboard` | Redirects/renders role-matched dashboard (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) |
| `UsersController` | `GET /Users`, `POST /Users/SetActive`, `POST /Users/SoftDelete`, `POST /Users/Restore`, `GET/POST /Users/AssistantPermissions` | `Admin` |
| `RegistrationRequestsController` | `GET /RegistrationRequests`, `POST /RegistrationRequests/Approve`, `POST /RegistrationRequests/Reject` | `Admin` |
| `SettingsController` | `GET/POST /Settings` | `Admin` |
| `AuditLogsController` | `GET /AuditLogs` | `Admin` |
| `BackupController` | `GET /Backup`, `POST /Backup/Export` | `Admin` |

### 4.3 Academic Structure, People & Scheduling
| Controller | Key Endpoints | Roles / Policies |
|---|---|---|
| `AcademicTermsController` | `Index`, `Create`, `Edit`, `SetCurrent` | `Admin` |
| `CoursesController` | `Index`, `Create`, `Edit`, `Delete` | `Admin` |
| `RoomsController` | `Index`, `Create`, `Edit` | `Admin` |
| `StudentsController` | `Index`, `Details`, `Create`, `Edit`, `SoftDelete`, `Restore`, `QrCard`, `MyQrCard`, `QrImage`, `Import`, `DownloadImportTemplate` | `Admin`, `CanViewStudents`, `Student` (self QR) |
| `TeachersController` | `Index`, `Details`, `Create`, `Edit` | `Admin` (`Details` shared with `Teacher`) |
| `AssistantsController` | `Index`, `Create`, `Edit` | `Admin` |
| `ParentsController` | `Index`, `Details`, `Create`, `Edit`, `LinkStudent`, `UnlinkStudent` | `Admin` |
| `GroupsController` | `Index`, `Details`, `Create`, `Edit`, `AddSchedule`, `DeleteSchedule`, `Enroll`, `DropEnrollment`, `Transfer`, `PromoteWaitlist`, `CancelWaitlist` | `Admin`, `Teacher`, `CanManageSchedules` |
| `SessionsController` | `Index`, `Details`, `Cancel`, `Reschedule`, `Makeup` | `Admin`, `Teacher`, `CanManageSchedules` |
| `CalendarController` | `GET /Calendar` (`Index`) | `[Authorize]` (scoped by role) |

### 4.4 Attendance, Content, Assessment & AI
| Controller | Key Endpoints | Roles / Policies |
|---|---|---|
| `AttendanceController` | `Index`, `Take`, `QrScanner`, `POST QrCheckIn` (JSON), `History`, `AbsenceReport` | `Admin`, `Teacher`, `CanTakeAttendance`, `Student` (`History`) |
| `LecturesController` | `Index`, `Details`, `Download`, `Create`, `Edit`, `Delete` | `Admin`, `Teacher`, `CanManageContent`, `Student` |
| `AssignmentsController` | `Index`, `Details`, `Create`, `Edit`, `POST Submit`, `GET/POST Grade`, `DownloadSubmission` | `Admin`, `Teacher`, `Student` |
| `QuestionsController` | `Index`, `CreateTopic`, `DeleteTopic`, `Create`, `Edit`, `Delete` | `Admin`, `Teacher` |
| `QuizzesController` | `Index`, `Details`, `Create`, `Edit`, `AddQuestion`, `UpdateQuizQuestion`, `RemoveQuestion`, `Publish`, `Close`, `Start`, `Take`, `POST Autosave` (JSON), `POST Submit`, `Result`, `Grade`, `Analytics` | `Admin`, `Teacher`, `Student` |
| `GradebookController` | `Index`, `Student`, `CreateManual`, `EditManual`, `DeleteManual` | `Admin`, `Teacher`, `Student` |
| `AiInsightsController` | `Index`, `RefreshAll`, `GenerateQuestions`, `SaveGeneratedQuestions`, `POST SummarizeLecture` (JSON), `StudyPlan` | `Admin`, `Teacher`, `Student` (`StudyPlan`) |

### 4.5 Finance, Reports, Parent Portal & Feedback
| Controller | Key Endpoints | Roles / Policies |
|---|---|---|
| `PlansController` | `Index`, `Create`, `Edit`, `ToggleActive` | `Admin` |
| `SubscriptionsController` | `Index`, `Details`, `Create`, `Edit`, `Cancel`, `GenerateInstallments`, `Overdue`, `SendOverdueReminders` | `Admin`, `CanRecordPayments` |
| `PaymentsController` | `Index`, `Record`, `Refund`, `Receipt` (PDF/Print) | `Admin`, `CanRecordPayments` |
| `ExpensesController` | `Index`, `Create`, `Edit`, `Delete`, `ProfitLoss` | `Admin` |
| `TeacherPayRulesController` | `Index`, `Create`, `Edit`, `Delete`, `PayoutReport` | `Admin` (`PayoutReport` shared with `Teacher`) |
| `ReportsController` | `Index`, `Financial`, `ExportFinancialExcel`, `ExportFinancialPdf`, `Attendance`, `ExportAttendanceExcel`, `ExportAttendancePdf`, `Performance`, `ExportPerformanceExcel`, `ExportPerformancePdf`, `StudentProgressPdf` | `Admin`, `Teacher`, `CanViewReports`, `Parent` (`StudentProgressPdf`) |
| `ParentController` | `Children`, `Progress`, `Dues`, `Receipts`, `Receipt`, `POST PayDue` | `Parent` (enforces child ownership) |
| `AnnouncementsController` | `Index`, `Create` | `[Authorize]` (`Create` restricted to `Admin`/`Teacher`) |
| `FeedbackController` | `Index`, `Create` | `[Authorize]` (`Student` creates; `Admin`/`Teacher` review) |
