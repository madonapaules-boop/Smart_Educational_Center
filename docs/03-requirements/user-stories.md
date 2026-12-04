# User Stories — Smart Educational Center Management Platform

> **Task:** T1.2 — Requirements Gathering  
> **Total Stories:** 58 (`US-01`–`US-58`) across 5 authenticated roles + Visitor / Cross-Cutting  
> **Format:** `"As a <role>, I want <capability> so that <benefit>."`  
> **Coverage:** Every Functional Requirement (`FR1`–`FR54`) and Non-Functional Requirement (`NFR1`–`NFR10`) maps to at least one story below.

---

## Summary by Role

| Role / Group | Story Range | Count |
|---|---|---|
| **Admin (`Admin`)** | `US-01` – `US-22` | 22 |
| **Teacher (`Teacher`)** | `US-23` – `US-35` | 13 |
| **Assistant (`Assistant`)** | `US-36` – `US-39` | 4 |
| **Student (`Student`)** | `US-40` – `US-48` | 9 |
| **Parent (`Parent`)** | `US-49` – `US-54` | 6 |
| **Visitor & Cross-Cutting** | `US-55` – `US-58` | 4 |
| **Total** | **`US-01` – `US-58`** | **58** |

---

## 1. Admin (`Admin`)

### `US-01` — Secure Login and Logout
- **Priority:** `M` | **Requirements:** `FR1`, `NFR2` | **Task:** `T2.1`
- **Story:** As an `Admin`, I want to sign in securely with my email and password and sign out when finished so that center operations remain protected from unauthorized access.
- **Acceptance Criteria:**
  - Valid credentials authenticate via ASP.NET Identity cookie authentication and redirect to the `Admin` dashboard.
  - Passwords are stored hashed; login forms enforce `[ValidateAntiForgeryToken]` over HTTPS (`NFR2`).
  - Repeated failed login attempts trigger lockout/throttling (`NFR2`).
  - Deactivated accounts are rejected even with valid passwords (`BR-13`).
  - Signing out clears the authentication cookie and redirects to the public home or login page.

### `US-02` — Role-Based Authorization and Assistant Permissions
- **Priority:** `M` | **Requirements:** `FR2`, `NFR2`, `NFR3` | **Task:** `T2.1`
- **Story:** As an `Admin`, I want to enforce role-based access across all 5 roles and configure granular permissions per `Assistant` so that staff only access features I authorize.
- **Acceptance Criteria:**
  - Every protected controller/action enforces `[Authorize(Roles = ...)]` using centralized role constants (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`).
  - `Admin` can toggle per-assistant permission flags (e.g., `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`).
  - Every assistant service call and UI action checks those flags (`BR-14`); unauthorized attempts return `403 Forbidden` (`BR-07`).

### `US-03` — Review and Approve/Reject Registration Requests
- **Priority:** `S` | **Requirements:** `FR3`, `FR37` | **Task:** `T2.1`
- **Story:** As an `Admin`, I want to review incoming `RegistrationRequest` entries and approve or reject them so that only verified students, parents, or teachers receive accounts.
- **Acceptance Criteria:**
  - `Admin` views paginated `Pending` registration requests with applicant name, unique email, phone, requested role, and notes.
  - Approving assigns the final role chosen by `Admin`, transitions status `Pending → Approved`, creates the `ApplicationUser` (plus profile entity), records `ReviewedBy`/`ReviewedAt`, and sends an email with a password-setup link (`FR37`, `D-09`).
  - Rejecting transitions status `Pending → Rejected` and sends an outcome email to the applicant.

### `US-04` — Activate and Deactivate User Accounts
- **Priority:** `M` | **Requirements:** `FR4`, `NFR2` | **Task:** `T2.1`
- **Story:** As an `Admin`, I want to activate or deactivate any user account so that former staff or suspended users lose access immediately without losing historical records.
- **Acceptance Criteria:**
  - `Admin` can toggle active status on `Teacher`, `Assistant`, `Student`, and `Parent` accounts (excluding self-lockout).
  - Deactivated users cannot log in (`BR-13`) and receive a clear inactive-account message.
  - Historical attendance, grades, and payments remain intact (`D-16`).

### `US-05` — Manage Students (CRUD, Search, Filter, Photo, QR ID Card)
- **Priority:** `M` | **Requirements:** `FR5`, `NFR1`, `NFR6` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to create, edit, search, filter, and generate QR ID cards with photos for `Student` records so that student profiles and door check-ins stay accurate.
- **Acceptance Criteria:**
  - Student list is paginated (default 10, max 50) and supports search by name/phone/email and filter by group/status.
  - Uploaded profile photos pass extension/content-type/size validation and save with randomized filenames under `wwwroot/uploads/` (`BR-15`).
  - Each student has a downloadable/printable QR ID card (`QRCoder`) containing the student's unique identifier/code.

### `US-06` — Import Students from Excel
- **Priority:** `C` | **Requirements:** `FR8` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to bulk-import students from an Excel file so that onboarding an existing center takes minutes instead of manual data entry.
- **Acceptance Criteria:**
  - System provides a downloadable `.xlsx` template (`ClosedXML`) and validates uploaded `.xlsx` files (`BR-15`).
  - Row-level validation reports duplicate emails (`D-09`) or missing required fields clearly without partial corrupt writes.
  - Valid rows create `Student` records and return a summary count of imported vs. skipped/invalid rows.

### `US-07` — Manage Parents and Link to Multiple Students
- **Priority:** `M` | **Requirements:** `FR6`, `NFR3` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to manage `Parent` profiles and link each parent to one or more `Student` records with their relationship so that families can monitor all their children from one account.
- **Acceptance Criteria:**
  - `Admin` can create/edit `Parent` records (`UserId`, `FullName`, `Phone`, `Email`, `Address`) and link/unlink `ParentStudent` pairs with `Relationship`.
  - Duplicate `(ParentId, StudentId)` links are rejected by both service validation and a unique database index.
  - Linked parents immediately see only those linked students in their portal (`BR-04`).

### `US-08` — Manage Teachers and Assistants
- **Priority:** `M` | **Requirements:** `FR7` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to create, update, search, and manage `Teacher` and `Assistant` profiles so that teaching and front-desk staffing stay up to date.
- **Acceptance Criteria:**
  - `Admin` can create/edit `Teacher` and `Assistant` records with unique emails (`D-09`), phone numbers, and subjects/notes.
  - Lists are paginated and searchable; deactivating or soft-deleting preserves historical sessions, grades, and audit logs.

### `US-09` — Manage Academic Years and Terms
- **Priority:** `S` | **Requirements:** `FR9` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to define `Academic Term` periods with academic year, start/end dates, and current-term flag so that schedules and sessions stay organized by term.
- **Acceptance Criteria:**
  - `Admin` creates/edits `AcademicTerm` (`Name`, `AcademicYear`, `StartDate`, `EndDate`, `IsCurrent`).
  - `EndDate` must be after `StartDate`; marking a term `IsCurrent` updates term filtering across schedules and dashboards.

### `US-10` — Manage Courses, Rooms, and Groups
- **Priority:** `M` | **Requirements:** `FR10`, `FR11` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to manage `Course`, `Room`, and `Group` records with capacity, grade level, and assigned `Teacher` so that every class has clear ownership and limits.
- **Acceptance Criteria:**
  - `Admin` can CRUD `Course`, `Room` (`Name`, `Capacity`, `IsActive`), and `Group` (linked to one `Course`, one `Teacher`, level, and positive `Capacity`).
  - Inactive rooms cannot be assigned to new `Group Schedule` entries.

### `US-11` — Create Weekly Group Schedules with Auto-Sessions and Conflict Detection
- **Priority:** `M` / `S` | **Requirements:** `FR12`, `FR11` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to define weekly `Group Schedule` slots that automatically generate `Session` dates while checking for teacher and room conflicts so that double-bookings never happen.
- **Acceptance Criteria:**
  - Creating/editing a `GroupSchedule` (`DayOfWeek`, `StartTime`, `EndTime`, `RoomId`, `TermId`) validates `EndTime > StartTime`.
  - `IConflictChecker` blocks saving if the assigned `Teacher` or `Room` overlaps any active schedule/session (`BR-02`) and returns the exact conflict reason.
  - Saving a valid schedule automatically generates `Session` rows (`Status = Scheduled`) across the `AcademicTerm` date range.

### `US-12` — Cancel, Reschedule, or Add Makeup Sessions
- **Priority:** `S` | **Requirements:** `FR13`, `FR36`, `FR37` | **Task:** `T2.2`, `T3.1`
- **Story:** As an `Admin`, I want to cancel a `Session`, reschedule it, or add a makeup `Session` and notify affected people automatically so that schedule changes never catch students or parents off guard.
- **Acceptance Criteria:**
  - Cancelling transitions `Session` status `Scheduled → Cancelled`.
  - Rescheduling (`Scheduled → Rescheduled`) or adding a makeup `Session` (linked to the cancelled session) runs `IConflictChecker` for teacher, room, and enrolled students (`BR-02`).
  - Confirming any change invokes `INotificationService` to notify the group's students, parents, and teacher (in-app + email, `Part 4.9`).

### `US-13` — Enroll Students, Manage Waitlist, and Transfer Groups
- **Priority:** `M` | **Requirements:** `FR14` | **Task:** `T2.2`
- **Story:** As an `Admin`, I want to enroll students in groups, place excess requests on a `Waitlist Entry`, and transfer enrollments between groups so that group capacities are respected fairly.
- **Acceptance Criteria:**
  - Enrolling checks student schedule conflicts (`BR-02`) and group capacity (`BR-01`).
  - If the group is full, a `WaitlistEntry` (`Status = Waiting`, sequential `Position`) is created instead of exceeding capacity (`BR-01`).
  - Dropping (`Active → Dropped`) or transferring (`Active → Transferred`) frees a seat and allows promoting the next `Waiting` student (`Waiting → Promoted`).

### `US-14` — Configure Subscription Plans, Discounts, and Scholarships
- **Priority:** `M` | **Requirements:** `FR29` | **Task:** `T2.5`
- **Story:** As an `Admin`, I want to create `Subscription Plan` rules (monthly, per-term, or per-session) and apply percentage or fixed discounts/scholarships so that tuition pricing matches real center policies.
- **Acceptance Criteria:**
  - Plans support `Monthly`, `PerTerm`, and `PerSession` billing modes with `decimal(18,2)` amounts (`BR-08`).
  - Discounts and scholarships calculate `NetAmount` accurately and reject rules that would make `NetAmount < 0` (`BR-09`).

### `US-15` — Manage Student Subscriptions and Installment Schedules
- **Priority:** `M` / `S` | **Requirements:** `FR29`, `FR30`, `FR32` | **Task:** `T2.5`
- **Story:** As an `Admin`, I want to assign `Subscription` commitments with optional `Installment` schedules to enrolled students so that expected dues and due dates are tracked clearly.
- **Acceptance Criteria:**
  - Each `Subscription` stores plan, discount/scholarship, `NetAmount`, and `SubscriptionStatus` (`Active`, `Paid`, `Overdue`, `Cancelled`).
  - Split `Installment` rows sum exactly to `NetAmount`, each with `DueDate`, `Amount`, `PaidAmount`, and `InstallmentStatus` (`Pending`, `Paid`, `PartiallyPaid`, `Overdue`).

### `US-16` — Record Center Expenses and View Profit/Loss Summary
- **Priority:** `C` | **Requirements:** `FR34` | **Task:** `T2.5`
- **Story:** As an `Admin`, I want to log center `Expense` entries by category and view a profit-and-loss summary so that I understand net financial performance beyond gross collections.
- **Acceptance Criteria:**
  - `Admin` records `Expense` (`Category`, `Amount` as `decimal(18,2)`, `Date`, `Notes`, `CreatedBy`).
  - Profit/loss summary compares completed payment inflows against recorded expenses over a selected date range.

### `US-17` — Configure Teacher Revenue-Share Rules and Payout Report
- **Priority:** `C` | **Requirements:** `FR35` | **Task:** `T2.5`
- **Story:** As an `Admin`, I want to define `TeacherPayRule` agreements (percentage, fixed per session, or monthly) and generate payout reports so that teacher compensation is transparent and error-free.
- **Acceptance Criteria:**
  - `Admin` configures `TeacherPayRule` (`Percentage`, `FixedPerSession`, or `Monthly`, optionally scoped to a `Group`).
  - Payout report computes each teacher's earned amount from completed payments or held sessions for the selected period.

### `US-18` — Broadcast Announcements
- **Priority:** `S` | **Requirements:** `FR38`, `FR36`, `FR37` | **Task:** `T3.1`
- **Story:** As an `Admin`, I want to publish an `Announcement` targeting the entire center, a specific `Group`, or a specific role so that important updates reach the right audience immediately.
- **Acceptance Criteria:**
  - `Admin` selects `AnnouncementAudience` (`Center`, `Group`, or `Role`), target `GroupId`/`RoleName`, title, body, and optional email flag.
  - Publishing creates `Notification` entries for all matched active users (and sends email when selected).

### `US-19` — View Admin Dashboard, Export Reports, and Inspect AI Insights
- **Priority:** `M` / `S` | **Requirements:** `FR41`, `FR42`, `FR44`, `FR48` | **Task:** `T3.2`, `T3.3`
- **Story:** As an `Admin`, I want a live center dashboard, exportable PDF/Excel reports, and center-wide AI Insights showing at-risk students so that I can act on academic and financial trends early.
- **Acceptance Criteria:**
  - Dashboard shows KPIs: active students, today's sessions, overall attendance rate, monthly income, overdue total, and count of `High`-risk students.
  - Reports center exports financial, attendance, and performance reports to PDF (`IPdfService`) and Excel (`ClosedXML`).
  - AI Insights lists `StudentRiskSnapshot` rows with score (0–100), `RiskLevel` (`Low`/`Medium`/`High`), human-readable reason strings, and current `AI Mode` badge (`Local`/`Advanced`).

### `US-20` — Configure Center Settings and AI Mode
- **Priority:** `M` / `C` | **Requirements:** `FR49`, `FR48`, `NFR10` | **Task:** `T2.1`, `T3.3`
- **Story:** As an `Admin`, I want to configure the center's name, logo, theme colors, contact details, currency label, and view the active AI mode so that the platform reflects our center's identity.
- **Acceptance Criteria:**
  - Updating `Center` settings (`CenterId = 1`) validates uploaded logo (`BR-15`) and applies name, logo, primary/secondary colors, and currency label across the layout.
  - Current `AI Mode` (`Local` or `Advanced`) displays clearly on a status badge; if `Advanced` lacks a key or fails, the system falls back to `Local` (`BR-17`).

### `US-21` — Inspect Audit Log
- **Priority:** `S` | **Requirements:** `FR50`, `NFR8` | **Task:** `T2.1`
- **Story:** As an `Admin`, I want to inspect an immutable `AuditLog` of grade edits, payment changes/refunds, and deletions so that accountability is maintained across staff.
- **Acceptance Criteria:**
  - Every grade modification, payment/refund action, and soft-delete/restore automatically writes an `AuditLog` row (`UserId`, `Action`, `EntityName`, `EntityId`, `OldValue`, `NewValue`, UTC `Timestamp`, `IpAddress`) inside the same service transaction (`BR-16`, `Part 13.2`).
  - `Admin` can filter the paginated audit log by user, entity, action, and date range; records are read-only.

### `US-22` — Soft Delete / Restore and Database Backup Export
- **Priority:** `C` | **Requirements:** `FR51`, `FR52`, `NFR5` | **Task:** `T2.1`, `T3.2`
- **Story:** As an `Admin`, I want to soft-delete and restore student/user accounts and export a database backup file so that accidental deletions are recoverable and center data is protected.
- **Acceptance Criteria:**
  - Soft-deleting a `Student` or user sets `IsDeleted = true` and `DeletedAt` (UTC), hiding them from standard lists while preserving payments, grades, and attendance (`BR-13`, `D-16`).
  - `Admin` can restore a soft-deleted record from a dedicated archive view (logged in `AuditLog`).
  - Backup export generates a downloadable backup/export package for `Admin` only and logs the action in `AuditLog`.

---

## 2. Teacher (`Teacher`)

### `US-23` — View Own Groups and Weekly Calendar
- **Priority:** `M` / `S` | **Requirements:** `FR15`, `FR21`, `NFR3` | **Task:** `T2.2`
- **Story:** As a `Teacher`, I want to view only my assigned `Group` classes and my weekly teaching `Session` calendar so that I can prepare for upcoming classes without clutter from other teachers.
- **Acceptance Criteria:**
  - Teacher group list and weekly calendar query only groups where `Group.TeacherId` matches the signed-in teacher (`BR-04`).
  - Attempting to access another teacher's group or session by URL ID returns `403 Forbidden` (`BR-07`).

### `US-24` — Take Manual Attendance for Own Sessions
- **Priority:** `M` | **Requirements:** `FR16`, `FR19`, `NFR3` | **Task:** `T2.3`, `T3.1`
- **Story:** As a `Teacher`, I want to mark each student `Present`, `Absent`, `Late`, or `Excused` in my session and automatically notify parents of absences so that attendance is captured accurately and parents stay informed.
- **Acceptance Criteria:**
  - Attendance roster includes only students with `Active` enrollment in that session's `Group` (`BR-03`).
  - Saving creates or updates at most one `Attendance` record per `(StudentId, SessionId)` (`BR-03`); edits to existing records log to `AuditLog`.
  - Any student saved with `AttendanceStatus.Absent` triggers `INotificationService` to notify linked parent(s) via in-app, email, and available WhatsApp link (`FR19`, `D-20`).

### `US-25` — View Attendance History, Rates, and Absence Report
- **Priority:** `M` | **Requirements:** `FR18` | **Task:** `T2.3`
- **Story:** As a `Teacher`, I want to view session attendance history, per-student attendance percentages, and an absence report for my groups so that I can spot chronically absent students.
- **Acceptance Criteria:**
  - Reports filter by group, date range, and student (restricted to the teacher's groups, `BR-04`).
  - Attendance rate is calculated consistently from recorded sessions (`Present`/`Late` vs. total held sessions) and lists consecutive/total absences clearly.

### `US-26` — Upload Lectures and Generate AI Summary
- **Priority:** `M` / `S` | **Requirements:** `FR20`, `FR45`, `NFR9` | **Task:** `T2.3`, `T3.3`
- **Story:** As a `Teacher`, I want to upload `Lecture` files or external video links to my group and optionally generate an AI summary so that students have structured materials and quick revision notes.
- **Acceptance Criteria:**
  - Teachers can attach a validated file (stored under `wwwroot/uploads/lectures/`, `BR-15`) or an external link (Zoom/Meet/YouTube/Drive, `D-13`).
  - Saving a lecture triggers an in-app notification to enrolled students (`Part 4.9`).
  - Clicking **Summarize** invokes `IAiService.SummarizeLectureAsync` (`Local` extractive Arabic/English summary by default, or `Advanced` with fallback, `BR-17`) without sending any student PII (`NFR9`).

### `US-27` — Create Assignments and Grade Student Submissions
- **Priority:** `M` | **Requirements:** `FR22`, `NFR4`, `NFR8` | **Task:** `T2.3`
- **Story:** As a `Teacher`, I want to create `Assignment` tasks with deadlines and grade student `Submission` entries with feedback so that homework is tracked and returned systematically.
- **Acceptance Criteria:**
  - Creating an assignment sets title, instructions, group, max score, and UTC deadline; students receive in-app + email notifications (`Part 4.9`).
  - Teacher sees submission status (`NotSubmitted`, `Submitted`, `Graded`) and `IsLate` flag (`D-18`).
  - Grading saves `Score`, `Feedback`, `GradedBy`, `GradedAt` (`Submitted → Graded`), checks `RowVersion` concurrency (`BR-10`), writes `AuditLog` on score edits (`BR-16`), and notifies student + parent (`Part 4.9`).

### `US-28` — Manage Topics and Question Bank
- **Priority:** `M` | **Requirements:** `FR23` | **Task:** `T2.4`
- **Story:** As a `Teacher`, I want to organize `Topic` tags per `Course` and build a reusable `Question Bank` (`MCQ`, `True/False`, `Written`) with difficulty levels so that I can assemble exams quickly and measure weak topics.
- **Acceptance Criteria:**
  - Questions link to a `Topic`, `QuestionType` (`MCQ`, `TrueFalse`, `Written`), `Difficulty` (`Easy`, `Medium`, `Hard`), default `Points`, and `QuestionOption` items where applicable.
  - `MCQ` and `TrueFalse` questions require exactly one marked correct option before saving.
  - Bank supports filtering by course, topic, type, and difficulty.

### `US-29` — Generate Draft Questions with AI and Review Before Saving
- **Priority:** `S` | **Requirements:** `FR46`, `FR23`, `NFR9` | **Task:** `T3.3`, `T2.4`
- **Story:** As a `Teacher`, I want to paste lecture text and generate draft `MCQ` and `True/False` questions via AI that I can edit before saving to the `Question Bank` so that exam preparation is faster without sacrificing accuracy.
- **Acceptance Criteria:**
  - Invokes `IAiService.GenerateQuestionsAsync(text, count, topicId)` using `Local` key-term masking offline (or `Advanced` with `Local` fallback, `BR-17`), logging to `AiRequestLog`.
  - Generated items appear in an editable preview marked `IsAiGenerated = true`; nothing is persisted to the `Question Bank` until the teacher reviews and explicitly saves.

### `US-30` — Build, Publish, and Close Quizzes/Exams
- **Priority:** `M` | **Requirements:** `FR24` | **Task:** `T2.4`
- **Story:** As a `Teacher`, I want to build a `Quiz / Exam` from the `Question Bank` with time limit, availability window, shuffling, and attempt limits so that online assessments run fairly under controlled rules.
- **Acceptance Criteria:**
  - Teacher selects `Type` (`Quiz` or `Exam`), `Group`, duration, `StartAt`/`EndAt` window, `MaxAttempts` (default 1, `D-19`), `ShuffleQuestions`, `ShuffleOptions`, and questions (`QuizQuestion`).
  - Questions and structure can only be edited while `QuizStatus.Draft` (`BR-18`); once published (`Draft → Published`) or once any attempt exists, question structure is locked.
  - Publishing notifies enrolled students (`Part 4.9`). Teacher can manually close (`Published → Closed`).

### `US-31` — Manually Grade Written Quiz Answers
- **Priority:** `M` | **Requirements:** `FR26`, `NFR4`, `NFR8` | **Task:** `T2.4`
- **Story:** As a `Teacher`, I want to manually grade `Written` answers in submitted `Quiz Attempt` records and add feedback so that open-ended questions contribute accurately to the final score.
- **Acceptance Criteria:**
  - Objective questions (`MCQ`/`TrueFalse`) are already auto-graded; attempts with written questions wait in `Submitted`/`AutoSubmitted` (`PendingManualGrade`, `BR-06`) until graded.
  - Teacher enters `AwardedPoints` (0 to question max points) and feedback per written `AttemptAnswer`, protected by `RowVersion` (`BR-10`).
  - Completing manual grading recalculates `TotalScore`, transitions attempt to `Graded`, logs changes to `AuditLog` (`BR-16`), and notifies student + parent (`Part 4.9`).

### `US-32` — View Exam Analytics
- **Priority:** `S` | **Requirements:** `FR27` | **Task:** `T2.4`
- **Story:** As a `Teacher`, I want to view exam analytics including grade distribution, average/min/max scores, and hardest questions so that I can identify misunderstood topics and reteach them.
- **Acceptance Criteria:**
  - Analytics page for a published/closed `Quiz` shows participation count, score distribution buckets, average score, and top missed questions ranked by error rate.
  - Access is restricted to the owning teacher (or `Admin`) (`BR-04`).

### `US-33` — Manage Group and Student Gradebook
- **Priority:** `M` | **Requirements:** `FR28`, `NFR4`, `NFR8` | **Task:** `T2.4`
- **Story:** As a `Teacher`, I want a unified `Gradebook` per `Group` and per `Student` combining assignments, quizzes, and manual grade entries so that I have one accurate academic record.
- **Acceptance Criteria:**
  - Displays all enrolled students in the group with columns for assignments, quizzes, manual grades, and overall average.
  - Inline/form edits to manual `Grade` records enforce `RowVersion` concurrency (`BR-10`) and log old/new values in `AuditLog` (`BR-16`).

### `US-34` — View Teacher Dashboard and Group AI Risk Insights
- **Priority:** `M` | **Requirements:** `FR41`, `FR44`, `NFR3` | **Task:** `T3.2`, `T3.3`
- **Story:** As a `Teacher`, I want a dashboard showing today's sessions, pending grading queues, and at-risk students in my groups with clear reasons so that I can intervene before a student drops out.
- **Acceptance Criteria:**
  - Teacher dashboard shows today's sessions, ungraded submissions/written quiz attempts, and `Medium`/`High` `StudentRiskSnapshot` alerts **only for students in the teacher's groups** (`BR-04`).
  - Each risk card shows score (0–100), level, and explainable reason strings (e.g., missed sessions, grade drop, overdue dues).

### `US-35` — Post Announcements to Own Groups
- **Priority:** `S` | **Requirements:** `FR38`, `FR36` | **Task:** `T3.1`
- **Story:** As a `Teacher`, I want to send an `Announcement` to students (and parents) of one of my own groups so that reminders about revisions or materials reach everyone quickly.
- **Acceptance Criteria:**
  - Teacher can target only groups they teach (`AnnouncementAudience.Group`, `BR-04`).
  - Saving creates in-app `Notification` entries for all active students in that group.

---

## 3. Assistant (`Assistant`)

### `US-36` — View Assistant Operational Dashboard and Today's Schedule
- **Priority:** `M` / `S` | **Requirements:** `FR41`, `FR15`, `FR2` | **Task:** `T3.2`, `T2.2`
- **Story:** As an `Assistant`, I want an operational dashboard displaying today's sessions and quick-action links permitted to my account so that I can manage front-desk rush hours smoothly.
- **Acceptance Criteria:**
  - Dashboard renders today's `Session` list and only the action buttons/modules enabled by the assistant's permissions (`BR-14`).
  - Direct navigation to disabled modules returns `403 Forbidden`.

### `US-37` — Scan Student QR Code for Session Check-In
- **Priority:** `S` / `M` | **Requirements:** `FR17`, `FR16`, `FR19` | **Task:** `T2.3`
- **Story:** As an `Assistant`, I want to scan a student's QR ID card with the browser camera to mark them `Present` in the active session so that door check-in takes seconds without paper lists.
- **Acceptance Criteria:**
  - Requires `CanTakeAttendance` permission (`BR-14`).
  - Scanning calls the JSON check-in endpoint, verifies the student is enrolled in that session's `Group` (`BR-03`), and records `AttendanceStatus.Present` once (subsequent duplicate scans return an "Already checked in" status without duplicating rows, `BR-03`).
  - Invalid/unenrolled QR codes return a clear error without modifying attendance.

### `US-38` — Record Cash/Transfer/Wallet Payments and Print PDF Receipt
- **Priority:** `M` | **Requirements:** `FR31`, `FR32`, `FR36`, `NFR4` | **Task:** `T2.5`, `T3.1`
- **Story:** As an `Assistant`, I want to record a student's cash, bank transfer, or mobile wallet `Payment` and immediately generate a PDF `Receipt` so that front-desk fee collection is accurate and verifiable.
- **Acceptance Criteria:**
  - Requires `CanRecordPayments` permission (`BR-14`).
  - Payment amount must be `> 0` and `<= Subscription.Remaining` (`decimal(18,2)`, overpayment rejected, `BR-08`).
  - Executed in a single database transaction with `RowVersion` concurrency check (`BR-10`, `NFR4`), generating a unique `ReceiptNumber`, updating `Installment`/`Subscription` statuses, writing `AuditLog` (`BR-16`), notifying the payer (`Part 4.9`), and returning a downloadable PDF `Receipt` (`IPdfService`).

### `US-39` — Search Students and Send One-Click WhatsApp Overdue Reminder
- **Priority:** `M` / `C` | **Requirements:** `FR5`, `FR32`, `FR39` | **Task:** `T2.2`, `T2.5`, `T3.1`
- **Story:** As an `Assistant`, I want to quickly search students, see their remaining/overdue balances, and open a prefilled WhatsApp message link so that follow-up with families stays fast and consistent.
- **Acceptance Criteria:**
  - Requires `CanViewStudents` permission (`BR-14`).
  - Student quick-search returns paginated matches by name, phone, or student code with remaining/overdue amounts evaluated on request (`BR-12`).
  - Clicking the WhatsApp action opens a `https://wa.me/...` URL with prefilled Arabic/English reminder text (`D-08`) using parent/student phone number.

---

## 4. Student (`Student`)

### `US-40` — View Student Dashboard, Personal Schedule, and QR ID Card
- **Priority:** `M` / `S` | **Requirements:** `FR41`, `FR15`, `FR5` | **Task:** `T3.2`, `T2.2`
- **Story:** As a `Student`, I want to view my dashboard, personal weekly `Session` calendar, and QR ID card so that I always know my class timings and can check in quickly at the door.
- **Acceptance Criteria:**
  - Dashboard shows upcoming sessions, pending assignments/quizzes, recent grades, and current dues summary for the signed-in student only (`BR-04`).
  - Student can display/download their personal QR ID card for `UC-06` door check-in.

### `US-41` — Access Enrolled Group Lectures Only
- **Priority:** `M` | **Requirements:** `FR21`, `FR20`, `NFR3` | **Task:** `T2.3`
- **Story:** As a `Student`, I want to view and download `Lecture` files and external video links only for groups I am enrolled in so that my study materials stay organized and private.
- **Acceptance Criteria:**
  - Lecture list shows only lectures belonging to groups where the student holds an `Active` `Enrollment` (`BR-04`).
  - Direct URL requests to lecture files or pages for unenrolled groups return `403 Forbidden` (`BR-07`, `BR-15`).

### `US-42` — Submit Assignment (File or Text) with Late Flag Transparency
- **Priority:** `M` | **Requirements:** `FR22` | **Task:** `T2.3`
- **Story:** As a `Student`, I want to submit an `Assignment` via text or file upload and clearly see whether my submission was on time or late so that my homework reaches the teacher reliably.
- **Acceptance Criteria:**
  - Student can submit text and/or an allowed file (`BR-15`) for assignments in enrolled groups (`BR-04`).
  - Submissions after the deadline are accepted and automatically flagged `IsLate = true` (`D-18`), transitioning status `NotSubmitted → Submitted`.
  - Resubmission before grading is blocked unless explicitly enabled by the teacher (`Part 4.7`).

### `US-43` — Take Timed Online Quiz with Autosave and Auto-Submit
- **Priority:** `M` | **Requirements:** `FR25`, `FR26`, `NFR1`, `NFR4` | **Task:** `T2.4`
- **Story:** As a `Student`, I want to take a timed online `Quiz / Exam` that automatically saves my answers as I go and submits automatically when time expires so that I never lose work on a connection drop or reload.
- **Acceptance Criteria:**
  - Starting an attempt checks group enrollment (`BR-04`), `QuizStatus.Published`, current UTC time within `[StartAt, EndAt]`, and `AttemptsUsed < MaxAttempts` (`BR-05`).
  - Reloading the page resumes the active `InProgress` attempt using the **server-calculated remaining time** (`StartedAt + Duration`, `BR-05`).
  - Selecting/typing answers posts to an AJAX autosave endpoint; late saves past deadline are rejected (`BR-05`).
  - At timeout, the attempt transitions `InProgress → AutoSubmitted`; double-submitting is idempotent (`BR-05`).
  - Objective questions auto-grade immediately (`BR-06`); objective-only quizzes transition directly to `Graded`.

### `US-44` — Review Quiz Results, Grades, and Attendance History
- **Priority:** `S` / `M` | **Requirements:** `FR27`, `FR28`, `FR18` | **Task:** `T2.4`, `T2.3`
- **Story:** As a `Student`, I want to review my graded quiz answers, personal `Gradebook`, and attendance history so that I understand my mistakes and track my academic standing.
- **Acceptance Criteria:**
  - Once an attempt is `Graded` (and review is allowed), the student views selected answers, correct answers, awarded points, and teacher feedback (`FR27`).
  - Personal gradebook and attendance history display only the signed-in student's records (`BR-04`).

### `US-45` — View Personalized AI Study Plan
- **Priority:** `C` | **Requirements:** `FR47`, `NFR9` | **Task:** `T3.3`
- **Story:** As a `Student`, I want to view a personalized AI study plan ordered by my weakest `Topic` scores so that I know which subjects to revise first.
- **Acceptance Criteria:**
  - Invokes `IAiService.BuildStudyPlanAsync(studentId)` using aggregated per-topic scores (offline `Local` template mode works without an API key, `D-05`).
  - Topics appear ordered weakest to strongest with suggested weekly study hours and explanation reasons; zero personal identifiers leave the server (`BR-17`, `NFR9`).

### `US-46` — View Dues and Pay Online (Sandbox)
- **Priority:** `M` / `S` | **Requirements:** `FR32`, `FR33`, `NFR4` | **Task:** `T2.5`, `T3.1`
- **Story:** As a `Student`, I want to see my `Subscription` balance, `Installment` due dates, and pay online through the payment gateway so that I can settle fees from home.
- **Acceptance Criteria:**
  - Displays `NetAmount`, paid sum, remaining balance, and `Overdue` installments evaluated on request (`BR-12`).
  - Clicking Pay Online creates a `Pending` `Payment` via `IPaymentGateway` (Paymob sandbox or Mock adapter, `D-07`).
  - Confirmed HMAC-verified webhook transitions payment `Pending → Completed` idempotently (`BR-11`) and issues a PDF `Receipt`.

### `US-47` — Receive In-App and Email Notifications
- **Priority:** `M` / `S` | **Requirements:** `FR36`, `FR37` | **Task:** `T2.1`, `T3.1`
- **Story:** As a `Student`, I want to receive in-app notifications (with unread bell count) and key email alerts for lectures, assignments, quiz results, session changes, and dues so that I never miss important deadlines.
- **Acceptance Criteria:**
  - Navbar notification bell fetches unread count and lists recent `Notification` items with direct links (`LinkUrl`) and mark-as-read action.
  - Key events listed in `Part 4.9` also dispatch SMTP emails via `IEmailSender` (`MailKit`) without leaking other students' data.

### `US-48` — Submit Optional Feedback Survey
- **Priority:** `C` | **Requirements:** `FR40` | **Task:** `T3.1`
- **Story:** As a `Student`, I want to submit a rating (1–5) and optional comment for my `Teacher` or `Group` so that the center can improve teaching quality.
- **Acceptance Criteria:**
  - Student can submit `StudentFeedback` (`Rating` 1–5, optional `Comment`) only for groups/teachers they are enrolled with (`BR-04`).
  - Aggregated ratings are visible to `Admin` (and optionally summarized to the teacher).

---

## 5. Parent (`Parent`)

### `US-49` — View Parent Dashboard Restricted to Linked Children
- **Priority:** `M` | **Requirements:** `FR41`, `FR6`, `NFR3` | **Task:** `T3.1`, `T3.2`
- **Story:** As a `Parent`, I want a dashboard listing only my linked children with their attendance, latest grades, and dues status so that I can supervise my family in one place.
- **Acceptance Criteria:**
  - Every query filters strictly by `ParentStudent` linkage for the signed-in `Parent` (`BR-04`, `NFR3`).
  - Attempting to access an unlinked student's ID returns `403 Forbidden` or `404 NotFound` (`BR-07`).
  - Parent has zero academic edit controls (`D-03`).

### `US-50` — Monitor Child Attendance, Grades, and Teacher Notes
- **Priority:** `M` / `S` | **Requirements:** `FR18`, `FR28`, `FR27`, `NFR3` | **Task:** `T3.1`, `T2.3`, `T2.4`
- **Story:** As a `Parent`, I want to view each linked child's detailed attendance log, assignment feedback, and quiz/gradebook scores so that I know how they are performing academically.
- **Acceptance Criteria:**
  - Parent switches between linked children and inspects read-only attendance history, graded submissions, quiz results, and gradebook summaries (`BR-04`, `D-03`).

### `US-51` — Receive Automatic Absence and Payment Alerts
- **Priority:** `M` / `S` | **Requirements:** `FR19`, `FR32`, `FR36`, `FR37` | **Task:** `T2.3`, `T3.1`
- **Story:** As a `Parent`, I want to receive automatic alerts whenever my child is marked `Absent` or has a payment due/overdue so that I can follow up immediately.
- **Acceptance Criteria:**
  - Marking a student `Absent` creates an in-app `Notification` and sends an email (`MailKit`) to all linked `Parent` accounts (`D-20`, `Part 4.9`).
  - Overdue/due-soon installments trigger parent notifications (`Part 4.9`).

### `US-52` — View Child Dues and Pay Online
- **Priority:** `M` / `S` | **Requirements:** `FR32`, `FR33`, `NFR4` | **Task:** `T3.1`, `T2.5`
- **Story:** As a `Parent`, I want to view my linked children's subscription balances and pay overdue or upcoming installments online so that I do not have to visit the center in person to pay fees.
- **Acceptance Criteria:**
  - Parent views subscriptions, installments, paid amounts, and remaining balances only for linked children (`BR-04`).
  - Online payment initializes a `Pending` payment through `IPaymentGateway` (Paymob sandbox or Mock, `D-07`), validates `Amount <= Remaining` (`BR-08`), and confirms exclusively via HMAC-verified idempotent webhook (`BR-11`).

### `US-53` — Download Payment PDF Receipts
- **Priority:** `M` | **Requirements:** `FR31`, `FR33` | **Task:** `T2.5`, `T3.1`
- **Story:** As a `Parent`, I want to download official PDF `Receipt` documents for completed payments on my children's subscriptions so that I have permanent proof of payment.
- **Acceptance Criteria:**
  - Receipt download endpoint verifies `ParentStudent` ownership (`BR-07`) and `PaymentStatus.Completed`.
  - PDF generated via `IPdfService` (`QuestPDF`) includes `Center` name/logo, `ReceiptNumber`, student name, payment method, `decimal(18,2)` amount in configured currency, and Cairo display date.

### `US-54` — Download Child Progress Report PDF
- **Priority:** `S` | **Requirements:** `FR43`, `FR42` | **Task:** `T3.2`
- **Story:** As a `Parent`, I want to download a comprehensive Student Progress Report PDF for my child so that I can keep or share an official summary of their attendance, grades, and teacher notes.
- **Acceptance Criteria:**
  - Endpoint verifies `ParentStudent` ownership (`BR-04`, `BR-07`).
  - Generated PDF (`IPdfService`) summarizes attendance rate, group enrollments, assignment/quiz scores, and financial balance in a clean Arabic/English layout.

---

## 6. Visitor & Cross-Cutting System Stories

### `US-55` — Browse Public Center Website
- **Priority:** `S` | **Requirements:** `FR54` | **Task:** `T3.2`
- **Story:** As a `Visitor`, I want to browse the center's public pages (home, courses, teachers, public schedule, and contact info) so that I can evaluate the center before registering.
- **Acceptance Criteria:**
  - Public routes are accessible without authentication (`[AllowAnonymous]`) and expose zero private student/parent/financial data (`NFR3`).
  - Displays center info (`Center` settings), published courses, teacher profiles, public schedules, and contact details.

### `US-56` — Submit Public Registration Request
- **Priority:** `S` | **Requirements:** `FR3`, `FR54` | **Task:** `T3.2`, `T2.1`
- **Story:** As a `Visitor`, I want to submit an online `RegistrationRequest` specifying my contact details and requested role so that the center `Admin` can approve and create my account.
- **Acceptance Criteria:**
  - Public form validates `FullName`, unique `Email` (`D-09`), `Phone`, and `RequestedRole`, protected by `[ValidateAntiForgeryToken]`.
  - Submitting persists a `RegistrationRequest` with `Status = Pending` and displays a confirmation message.

### `US-57` — Switch Interface Language Between Arabic (RTL) and English (LTR)
- **Priority:** `S` | **Requirements:** `FR53`, `NFR6` | **Task:** `T1.5`, `T2.1`
- **Story:** As a user of any role, I want to switch the interface between Arabic (default, RTL) and English (LTR) so that I can use the platform comfortably in my preferred language.
- **Acceptance Criteria:**
  - Language switcher updates the request localization culture cookie (`D-12`) and sets `dir="rtl"` for `ar` (default) or `dir="ltr"` for `en`.
  - All visible labels, navigation menus, validation messages, and enum status badges load from `.ar.resx`/`.en.resx` resource files (`Part 10.1`) with responsive layout at desktop, tablet, and phone widths (`NFR6`).

### `US-58` — Reset Forgotten Password via Email
- **Priority:** `M` | **Requirements:** `FR1`, `NFR2` | **Task:** `T2.1`, `T3.1`
- **Story:** As a registered user, I want to request a password reset link by email and set a new password securely so that I can regain access if I forget my credentials.
- **Acceptance Criteria:**
  - Forgot-password form returns a generic confirmation message regardless of whether the email exists (preventing user enumeration, `NFR2`).
  - When the email matches an active user, a time-limited Identity reset token link is emailed via SMTP (`IEmailSender`).
  - Resetting enforces password complexity rules and invalidates the token after single use.
