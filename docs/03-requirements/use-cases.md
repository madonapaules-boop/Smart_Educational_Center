# Top 20 Use Cases — Smart Educational Center Management Platform

> **Task:** T1.2 — Requirements Gathering  
> **Format:** Structured textual specification (Actors, Preconditions, Main Flow, Alternate/Exception Flows, Postconditions)  
> **Downstream Consumers:** `T1.3` (Use Case, Sequence, Activity, and State Diagrams), `T1.4` (Service Contracts), `T3.4` (Test Cases)

---

## Use Cases Index

| ID | Use Case | Primary Actor | Key Requirements |
|---|---|---|---|
| `UC-01` | Login & Role-Based Access Control | Any Registered User | `FR1`, `FR2`, `FR4`, `NFR2` |
| `UC-02` | Registration Request Approval | `Admin` | `FR3`, `FR37` |
| `UC-03` | Create Group with Schedule & Conflict Detection | `Admin` | `FR10`, `FR11`, `FR12` |
| `UC-04` | Enroll Student with Waitlist Handling | `Admin` | `FR14`, `BR-01`, `BR-02` |
| `UC-05` | Take Manual Attendance & Trigger Absence Alert | `Teacher` / `Assistant` | `FR16`, `FR19`, `FR36`, `FR37` |
| `UC-06` | QR Check-In | `Assistant` / `Teacher` | `FR17`, `FR16`, `BR-03` |
| `UC-07` | Upload Lecture (File or Video Link) | `Teacher` | `FR20`, `FR21`, `FR36` |
| `UC-08` | Submit Assignment | `Student` | `FR22`, `D-18`, `BR-15` |
| `UC-09` | Grade Assignment Submission | `Teacher` | `FR22`, `FR36`, `FR50` |
| `UC-10` | Build & Publish Quiz/Exam | `Teacher` | `FR23`, `FR24`, `FR36` |
| `UC-11` | Take Timed Online Quiz (Autosave & Auto-Submit) | `Student` | `FR25`, `FR26`, `NFR4` |
| `UC-12` | Manual Grade Written Quiz Answers | `Teacher` | `FR26`, `FR27`, `FR28`, `FR50` |
| `UC-13` | Record Offline Payment & Generate PDF Receipt | `Admin` / `Assistant` | `FR31`, `FR32`, `FR36`, `FR50`, `NFR4` |
| `UC-14` | Pay Online & Confirm via Webhook | `Parent` / `Student` | `FR33`, `FR31`, `FR36`, `FR37`, `NFR4` |
| `UC-15` | Evaluate Overdue Dues & Send Reminders | `Admin` / `Assistant` | `FR32`, `FR36`, `FR37`, `FR39` |
| `UC-16` | Parent Views Child Progress & Exports PDF | `Parent` | `FR6`, `FR18`, `FR28`, `FR43`, `NFR3` |
| `UC-17` | Compute Student Risk Score | `Admin` / `Teacher` | `FR44`, `FR36`, `FR48`, `NFR9` |
| `UC-18` | Generate Draft Questions from Lecture Text | `Teacher` | `FR46`, `FR23`, `FR48`, `NFR9` |
| `UC-19` | Publish Announcement | `Admin` / `Teacher` | `FR38`, `FR36`, `FR37` |
| `UC-20` | Export Database Backup | `Admin` | `FR52`, `FR50`, `NFR5`, `NFR2` |

---

## `UC-01` — Login & Role-Based Access Control
- **Related:** `FR1`, `FR2`, `FR4`, `NFR2` | `US-01`, `US-02`, `US-04`, `US-58` | **Task:** `T2.1`
- **Primary Actor:** Any Registered User (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`)
- **Preconditions:** User has an active `ApplicationUser` account (`IsDeleted = false`, `IsActive = true`).
- **Main Flow:**
  1. User navigates to `/Account/Login` over HTTPS and submits email and password with anti-forgery token (`NFR2`).
  2. System validates input annotations and verifies password hash via ASP.NET Identity.
  3. System checks that the account is active (`BR-13`) and not locked out (`NFR2`).
  4. System issues an encrypted authentication cookie containing user ID, role (`RoleName`), and linked profile claims (`StudentId`/`ParentId`/`TeacherId` for `ICurrentUserService`).
  5. System redirects the user to their role-specific dashboard (`FR41`).
  6. Subsequent requests pass `[Authorize(Roles = ...)]`, assistant permission checks (`BR-14`), and service-level record ownership checks (`BR-07`).
- **Alternate / Exception Flows:**
  - **A1 (Invalid Credentials / Lockout):** System increments failed attempts; after threshold, locks account temporarily and shows a generic invalid-login error without revealing which field failed.
  - **A2 (Deactivated Account):** System denies sign-in (`BR-13`) and displays an inactive-account notice.
  - **A3 (Unauthorized Resource / Role Mismatch):** Controller or `IOwnershipService` rejects access and returns `403 Forbidden` (`BR-07`).
- **Postconditions:** Authenticated session is active with least-privilege role and ownership claims; failed attempts are logged via `ILogger`.

---

## `UC-02` — Registration Request Approval
- **Related:** `FR3`, `FR37` | `US-03`, `US-56` | **Task:** `T2.1`, `T3.2`
- **Primary Actor:** `Admin` | **Secondary Actors:** `Visitor` (Applicant), Email Service (`MailKit`)
- **Preconditions:** A `Visitor` has submitted a `RegistrationRequest` (`Status = Pending`) with a unique email (`D-09`).
- **Main Flow:**
  1. `Admin` opens the Registration Requests list filtered by `Pending`.
  2. `Admin` inspects applicant details (`FullName`, `Email`, `Phone`, `RequestedRole`, `Notes`) and selects the final `RoleName` to grant.
  3. `Admin` clicks **Approve** (POST with anti-forgery).
  4. System verifies the email does not already exist in `ApplicationUser` (`D-09`), creates the `ApplicationUser` and corresponding profile entity (`Student`, `Parent`, or `Teacher`), and transitions `RegistrationRequest.Status` from `Pending` to `Approved` with `ReviewedBy` and UTC `ReviewedAt`.
  5. System generates an Identity password-setup token and sends an approval email via `IEmailSender` (`Part 4.9`).
- **Alternate / Exception Flows:**
  - **A1 (Reject Request):** `Admin` clicks **Reject**; system sets `Status = Rejected`, saves reviewer metadata, and sends a polite rejection email.
  - **A2 (Duplicate Email):** Email already registered in `ApplicationUser`; system blocks approval and shows a validation error.
- **Postconditions:** Request moves to terminal status (`Approved` or `Rejected`); approved users receive a password-setup link.

---

## `UC-03` — Create Group with Schedule & Conflict Detection
- **Related:** `FR10`, `FR11`, `FR12` | `US-10`, `US-11` | **Task:** `T2.2`
- **Primary Actor:** `Admin`
- **Preconditions:** At least one active `AcademicTerm`, `Course`, `Teacher`, and `Room` exist.
- **Main Flow:**
  1. `Admin` submits a new `Group` form (`CourseId`, `TeacherId`, `Level`, `Capacity`, `TermId`) along with one or more `GroupSchedule` slots (`DayOfWeek`, `StartTime`, `EndTime`, `RoomId`).
  2. System validates positive capacity and `EndTime > StartTime`.
  3. System invokes `IConflictChecker` to verify that neither the `Teacher` nor the `Room` has an overlapping active `GroupSchedule` or `Session` (`BR-02`).
  4. Inside one transaction, system saves the `Group`, saves the `GroupSchedule` rows, and generates `Session` records (`SessionStatus.Scheduled`) for all matching dates between `Term.StartDate` and `Term.EndDate`.
  5. System confirms creation and displays the generated session count.
- **Alternate / Exception Flows:**
  - **A1 (Teacher or Room Conflict):** `IConflictChecker` detects an overlap; system aborts saving and displays the exact conflicting group/room/time (`BR-02`).
  - **A2 (Inactive Room):** Selected room has `IsActive = false`; system rejects with validation error.
- **Postconditions:** `Group`, `GroupSchedule`, and `Scheduled` `Session` rows exist with zero teacher/room conflicts.

---

## `UC-04` — Enroll Student with Waitlist Handling
- **Related:** `FR14`, `FR11` | `US-13` | **Task:** `T2.2`
- **Primary Actor:** `Admin` | **Secondary Actor:** `Student`
- **Preconditions:** Active `Student` and `Group` exist. Student is not already actively enrolled in the group.
- **Main Flow:**
  1. `Admin` selects a `Student` and target `Group` to create an `Enrollment`.
  2. System calls `IConflictChecker` to ensure the `Group`'s scheduled sessions do not overlap the student's existing active enrollments (`BR-02`).
  3. System checks `Active` enrollment count against `Group.Capacity` (`BR-01`).
  4. Capacity is available: system creates `Enrollment` (`EnrollmentStatus.Active`) and confirms enrollment.
  5. *(Optional transfer/drop variant)* When an `Active` enrollment later becomes `Dropped` or `Transferred`, system checks the group's `WaitlistEntry` queue (`Waiting`) ordered by `Position` and promotes the first waiting student (`Waiting → Promoted`) if conflict-free.
- **Alternate / Exception Flows:**
  - **A1 (Group Full — Waitlist Created):** Active enrollments equal `Group.Capacity` (`BR-01`). System creates a `WaitlistEntry` (`WaitlistStatus.Waiting`, next `Position`) and informs the `Admin` instead of exceeding capacity.
  - **A2 (Student Schedule Conflict):** `IConflictChecker` finds an overlap with another enrolled group; enrollment is blocked with conflict details (`BR-02`).
  - **A3 (Already Enrolled / Waitlisted):** Duplicate active enrollment or waiting entry is rejected cleanly.
- **Postconditions:** Either `Enrollment` is `Active` within capacity (`BR-01`) or a `WaitlistEntry` is queued in `Waiting` state.

---

## `UC-05` — Take Manual Attendance & Trigger Absence Alert
- **Related:** `FR16`, `FR19`, `FR36`, `FR37` | `US-24`, `US-51` | **Task:** `T2.3`, `T3.1`
- **Primary Actor:** `Teacher` (own groups) or `Assistant` (with `CanTakeAttendance`) | **Secondary Actors:** `Parent`, Email Service (`MailKit`)
- **Preconditions:** `Session` exists and belongs to a `Group` with `Active` enrolled students; actor is authorized for that group (`BR-04`, `BR-14`).
- **Main Flow:**
  1. Actor opens the attendance sheet for a `Session`.
  2. System loads all students with `EnrollmentStatus.Active` in that `Group` (`BR-03`) and any existing `Attendance` marks.
  3. Actor selects `AttendanceStatus` (`Present`, `Absent`, `Late`, `Excused`) per student and submits.
  4. System upserts one `Attendance` row per `(StudentId, SessionId)` (`BR-03`), updates session status if applicable (`Scheduled → Held`), and writes `AuditLog` entries for any modified existing marks (`BR-16`).
  5. For every student newly marked `Absent`, system calls `INotificationService` inside the transaction (`Part 13.2`) to create an in-app `Notification` and queue/dispatch email (`MailKit`) + prefilled WhatsApp link availability for all linked `Parent` accounts (`D-20`, `Part 4.9`).
  6. System saves once and shows confirmation.
- **Alternate / Exception Flows:**
  - **A1 (Unauthorized Teacher / Assistant):** Teacher does not own the group (`BR-04`) or assistant lacks `CanTakeAttendance` (`BR-14`); returns `403 Forbidden`.
  - **A2 (Email Delivery Failure):** SMTP failure is logged without rolling back the saved attendance record or in-app notification.
- **Postconditions:** One `Attendance` record per enrolled student in the session; parents of absent students receive alerts.

---

## `UC-06` — QR Check-In
- **Related:** `FR17`, `FR16` | `US-37` | **Task:** `T2.3`
- **Primary Actor:** `Assistant` (with `CanTakeAttendance`) or `Teacher` | **Secondary Actor:** `Student`
- **Preconditions:** Active `Session` is open for check-in; student holds a QR ID card (`FR5`).
- **Main Flow:**
  1. Actor opens the QR Check-In screen for the active `Session` and enables the browser camera scanner.
  2. Student presents their QR ID card; browser JS decodes the student token and sends a POST JSON request (with anti-forgery header) to the check-in endpoint.
  3. System verifies actor authorization (`BR-04`/`BR-14`), locates the student, and checks `EnrollmentStatus.Active` in the session's `Group` (`BR-03`).
  4. System verifies no `Attendance` row exists yet for `(StudentId, SessionId)`, inserts `AttendanceStatus.Present`, and returns JSON `{ status: "CheckedIn", studentName, timestamp }`.
  5. UI displays a green confirmation banner and updates the live checked-in counter.
- **Alternate / Exception Flows:**
  - **A1 (Duplicate Scan):** `Attendance` row already exists for `(StudentId, SessionId)` (`BR-03`); system returns `{ status: "AlreadyCheckedIn" }` without inserting a duplicate.
  - **A2 (Not Enrolled / Soft-Deleted Student):** System returns `{ status: "NotEnrolled" }` (`400`/`403`) and plays an error cue.
  - **A3 (Camera Unavailable):** Actor switches to manual student search / `UC-05` fallback.
- **Postconditions:** Student is marked `Present` at most once for the session.

---

## `UC-07` — Upload Lecture (File or Video Link)
- **Related:** `FR20`, `FR21`, `FR36` | `US-26`, `US-41` | **Task:** `T2.3`, `T3.1`
- **Primary Actor:** `Teacher` (or `Admin`) | **Secondary Actor:** Enrolled `Student`s
- **Preconditions:** `Group` exists and belongs to the signed-in `Teacher` (`BR-04`).
- **Main Flow:**
  1. `Teacher` opens **Add Lecture** for their `Group` and enters title, description, and either an uploaded file or an external video link (`D-13`).
  2. If a file is uploaded, system validates extension, MIME content-type, and max size from configuration (`BR-15`), generates a randomized filename, and stores it under `wwwroot/uploads/lectures/`.
  3. System persists the `Lecture` linked to `GroupId`.
  4. System calls `INotificationService` to create an in-app `Notification` for all `Active` students in that `Group` (`Part 4.9`).
  5. Only students enrolled in that `Group` can see and download the lecture (`BR-04`, `BR-15`).
- **Alternate / Exception Flows:**
  - **A1 (Invalid File Type or Oversize):** System rejects the upload with a localized validation error (`BR-15`) without writing to disk.
  - **A2 (Unenrolled Student Download Attempt):** Direct file/lecture request by non-enrolled student returns `403 Forbidden` (`BR-07`, `BR-15`).
- **Postconditions:** Lecture is stored securely and visible strictly to the group's enrolled students and teacher.

---

## `UC-08` — Submit Assignment
- **Related:** `FR22` | `US-42` | **Task:** `T2.3`
- **Primary Actor:** `Student`
- **Preconditions:** `Assignment` exists for a `Group` where the `Student` has `EnrollmentStatus.Active` (`BR-04`).
- **Main Flow:**
  1. `Student` opens the `Assignment` details page and views instructions and deadline (converted from UTC to Cairo time, `D-17`).
  2. `Student` enters `TextAnswer` and/or attaches a solution file and submits.
  3. System verifies group enrollment (`BR-04`) and validates any uploaded file (`BR-15`, saved under `wwwroot/uploads/submissions/`).
  4. System compares current UTC timestamp against `Assignment.DueDate`: sets `IsLate = false` if on time, or `IsLate = true` if past deadline (`D-18`).
  5. System saves `AssignmentSubmission` with `SubmissionStatus.Submitted`, `SubmittedAt` (UTC), and confirmation banner.
- **Alternate / Exception Flows:**
  - **A1 (Already Submitted & Resubmission Disallowed):** System blocks duplicate submission unless teacher explicitly enabled resubmission before grading (`Part 4.7`).
  - **A2 (Invalid File):** System rejects disallowed extension/size (`BR-15`) and preserves form input.
- **Postconditions:** `AssignmentSubmission` exists in `Submitted` state with accurate `IsLate` flag; private submission file is served only to authorized teacher/admin/owner (`BR-15`).

---

## `UC-09` — Grade Assignment Submission
- **Related:** `FR22`, `FR36`, `FR50` | `US-27` | **Task:** `T2.3`, `T2.1`, `T3.1`
- **Primary Actor:** `Teacher` | **Secondary Actors:** `Student`, `Parent`
- **Preconditions:** `AssignmentSubmission` is in `Submitted` (or `Graded` for re-grading) state inside the teacher's `Group` (`BR-04`).
- **Main Flow:**
  1. `Teacher` opens submissions for an `Assignment`, reviews text/file (served through authorized download endpoint, `BR-15`), and notes any `IsLate` badge.
  2. `Teacher` enters `Score` (`0..MaxScore`), `Feedback`, and submits with `RowVersion`.
  3. System checks teacher ownership (`BR-07`), validates score range, and updates `AssignmentSubmission` (`Submitted → Graded`, `GradedBy`, `GradedAt` UTC).
  4. If an existing grade changed, system adds an `AuditLog` record (`BR-16`).
  5. System calls `INotificationService` to notify the `Student` and linked `Parent`(s) (`Part 4.9`) and commits in one transaction.
- **Alternate / Exception Flows:**
  - **A1 (Concurrency Conflict):** `RowVersion` mismatch triggers `DbUpdateConcurrencyException`; system returns a Conflict flash message asking to reload (`BR-10`, `Part 13.3`).
  - **A2 (Invalid Score):** Score `< 0` or `> MaxScore` returns validation error.
- **Postconditions:** Submission is `Graded`, audited if modified, and reflected in `Gradebook` (`FR28`).

---

## `UC-10` — Build & Publish Quiz/Exam
- **Related:** `FR23`, `FR24`, `FR36` | `US-28`, `US-30` | **Task:** `T2.4`, `T3.1`
- **Primary Actor:** `Teacher` | **Secondary Actor:** Enrolled `Student`s
- **Preconditions:** `Teacher` owns the target `Group` (`BR-04`) and has created `Topic`-tagged items in the `Question Bank`.
- **Main Flow:**
  1. `Teacher` creates a `Quiz` (`Type` = `Quiz` or `Exam`, `GroupId`, duration, `StartAt`, `EndAt`, `MaxAttempts`, `ShuffleQuestions`, `ShuffleOptions`) in `QuizStatus.Draft`.
  2. `Teacher` selects questions from the `Question Bank`, sets display order and optional `PointsOverride` (`QuizQuestion`), and system computes `TotalPoints`.
  3. `Teacher` clicks **Publish**.
  4. System verifies at least one question exists, `EndAt > StartAt`, and transitions `Quiz.Status` from `Draft` to `Published`.
  5. System invokes `INotificationService` to notify enrolled students (`Part 4.9`).
- **Alternate / Exception Flows:**
  - **A1 (Attempt Exists — Edit Blocked):** Teacher attempts to modify questions after publishing with existing attempts; system enforces `BR-18` and denies structural edits.
  - **A2 (Empty Quiz Publish):** Publishing with 0 questions fails validation.
- **Postconditions:** `Quiz` is `Published` and available to enrolled students during `[StartAt, EndAt]`.

---

## `UC-11` — Take Timed Online Quiz (Autosave & Auto-Submit)
- **Related:** `FR25`, `FR26`, `NFR4` | `US-43` | **Task:** `T2.4`
- **Primary Actor:** `Student`
- **Preconditions:** `Quiz` is `Published`, current UTC time is within `[StartAt, EndAt]`, student is actively enrolled (`BR-04`), and `AttemptsUsed < MaxAttempts` (`BR-05`).
- **Main Flow:**
  1. `Student` clicks **Start Quiz**; system creates a `QuizAttempt` (`Status = InProgress`, `StartedAt = UtcNow`, `AttemptNumber`) inside a transaction.
  2. System renders questions (applying `ShuffleQuestions`/`ShuffleOptions` if configured) and a countdown timer computed from `StartedAt + Duration` (`BR-05`).
  3. As the student selects/types answers, JS sends periodic/on-change AJAX POST requests to the autosave endpoint, saving `AttemptAnswer` rows while checking `UtcNow <= Deadline` (`BR-05`).
  4. Student clicks **Submit** (or countdown reaches `00:00`).
  5. System locks the attempt with `RowVersion` (`BR-10`), sets `SubmittedAt = UtcNow`, transitions status to `Submitted` (manual) or `AutoSubmitted` (timeout, `D-19`), and auto-grades all `MCQ` and `TrueFalse` answers (`BR-06`).
  6. If the quiz contains **no** `Written` questions, system sets `TotalScore` and transitions immediately to `AttemptStatus.Graded`; otherwise leaves `Written` answers as `PendingManualGrade` (`BR-06`).
- **Alternate / Exception Flows:**
  - **A1 (Page Reload Mid-Quiz):** System finds the active `InProgress` attempt and resumes it with the server-side remaining time (`BR-05`).
  - **A2 (Late Save / Expired Timer):** Autosave arriving after server deadline (`StartedAt + Duration + grace` or `EndAt`) is rejected and triggers auto-submit (`BR-05`).
  - **A3 (Double Submit / Concurrent Tab):** Second submit sees `Status != InProgress` (or catches concurrency) and returns the already-submitted result idempotently (`BR-05`).
- **Postconditions:** Attempt is finalized (`Submitted`/`AutoSubmitted`/`Graded`) with objective items scored reliably.

---

## `UC-12` — Manual Grade Written Quiz Answers
- **Related:** `FR26`, `FR27`, `FR28`, `FR36`, `FR50` | `US-31`, `US-32`, `US-33` | **Task:** `T2.4`, `T3.1`
- **Primary Actor:** `Teacher` | **Secondary Actors:** `Student`, `Parent`
- **Preconditions:** One or more `QuizAttempt` records are in `Submitted`/`AutoSubmitted` state with `Written` answers pending manual grading (`BR-06`).
- **Main Flow:**
  1. `Teacher` opens the Quiz grading queue for their group (`BR-04`).
  2. For each `Written` `AttemptAnswer`, `Teacher` reads the student's `TextAnswer`, enters `AwardedPoints` (`0..QuestionPoints`) and `Feedback`, and saves with `RowVersion`.
  3. System validates point bounds, updates `AttemptAnswer`, recalculates `QuizAttempt.TotalScore` (objective + written), and when all written items are graded, transitions `QuizAttempt.Status` to `Graded`.
  4. System updates/syncs `Gradebook` visibility, logs grade edits in `AuditLog` (`BR-16`), and calls `INotificationService` to notify `Student` and `Parent` (`Part 4.9`).
- **Alternate / Exception Flows:**
  - **A1 (Concurrency Conflict):** `RowVersion` mismatch displays Conflict notice (`BR-10`).
  - **A2 (Partial Grading Saved):** If some written answers remain ungraded, answers save safely while attempt remains awaiting completion before transitioning to `Graded`.
- **Postconditions:** `QuizAttempt` reaches `Graded`, `TotalScore` is final, and exam analytics (`FR27`) reflect updated scores.

---

## `UC-13` — Record Offline Payment & Generate PDF Receipt
- **Related:** `FR31`, `FR32`, `FR36`, `FR50`, `NFR4` | `US-38` | **Task:** `T2.5`, `T3.1`
- **Primary Actor:** `Admin` or `Assistant` (with `CanRecordPayments`) | **Secondary Actors:** `Student` / `Parent`, Email Service (`MailKit`)
- **Preconditions:** Active `Subscription` exists with `Remaining > 0` (`BR-08`); actor is authorized (`BR-14`).
- **Main Flow:**
  1. Actor opens the student's `Subscription`, reviews `NetAmount`, paid total, `Remaining`, and `Installment` rows.
  2. Actor enters `Amount` (`decimal(18,2)`), selects `PaymentMethod` (`Cash`, `Transfer`, or `Wallet`), optional target installment, and submits with `RowVersion`.
  3. Inside a database transaction (`NFR4`), system validates `Amount > 0` and `Amount <= Remaining` (`BR-08`).
  4. System creates `Payment` (`Status = Completed`, unique `ReceiptNumber`, UTC timestamp), applies amount to `Installment` rows (`Pending → PartiallyPaid | Paid`), updates `Subscription.Status` (`Active → Paid` if `Remaining == 0`), logs `AuditLog` (`BR-16`), and notifies the payer via `INotificationService` (`Part 4.9`).
  5. System generates and streams/links the PDF `Receipt` via `IPdfService` (`QuestPDF`).
- **Alternate / Exception Flows:**
  - **A1 (Overpayment Attempt):** `Amount > Remaining`; system rejects the transaction (`BR-08`) with a clear validation message.
  - **A2 (Concurrency Conflict):** Two users record a payment simultaneously; `RowVersion` check catches `DbUpdateConcurrencyException` (`BR-10`, `NFR4`) and asks to reload.
  - **A3 (Refund Flow):** Authorized `Admin` issues a refund by creating a compensating `Refunded` / negative record (`BR-08`) and logging to `AuditLog`, never deleting the original payment (`D-16`).
- **Postconditions:** Balances remain exact (`Remaining = NetAmount - Sum(Completed)`), audit trail recorded, and PDF receipt generated.

---

## `UC-14` — Pay Online & Confirm via Webhook
- **Related:** `FR33`, `FR31`, `FR36`, `FR37`, `NFR4` | `US-46`, `US-52`, `US-53` | **Task:** `T3.1`
- **Primary Actor:** `Parent` (linked child) or `Student` (own dues) | **Secondary Actor:** Payment Gateway (`Paymob Sandbox` or `Mock` Adapter)
- **Preconditions:** `Subscription` has `Remaining > 0`; actor owns the student/subscription (`BR-04`, `BR-07`).
- **Main Flow:**
  1. Actor clicks **Pay Online** on a due `Installment` or remaining balance and confirms amount (`<= Remaining`, `BR-08`).
  2. System creates a `Payment` record with `Method = Online`, `Status = Pending` (`Part 4.7`), and calls `IPaymentGateway.CreatePaymentIntentAsync(...)`.
  3. Actor completes test checkout in Paymob sandbox (or Mock checkout page, `D-07`).
  4. Payment gateway calls the application's webhook endpoint with transaction payload and HMAC signature.
  5. System verifies the HMAC signature via `IPaymentGateway` (`BR-11`), checks `ProviderTransactionId` for idempotency (`BR-11`), and within a transaction transitions `Payment.Status` from `Pending` to `Completed`, assigns `ReceiptNumber`, updates `Installment`/`Subscription` balances, writes `AuditLog`, and sends in-app + email receipt notification (`Part 4.9`).
- **Alternate / Exception Flows:**
  - **A1 (Invalid HMAC Signature):** Webhook returns `401/403` and performs zero database changes (`BR-11`).
  - **A2 (Duplicate Webhook Replay):** `ProviderTransactionId` already marked `Completed`; system returns `200 OK` without double-crediting (`BR-11`).
  - **A3 (Gateway Failure / Cancelled Payment):** Webhook/callback reports failure; `Payment.Status` transitions `Pending → Failed` and balance stays unchanged.
- **Postconditions:** Online payment is settled once and only once, with PDF `Receipt` ready for download.

---

## `UC-15` — Evaluate Overdue Dues & Send Reminders
- **Related:** `FR32`, `FR36`, `FR37`, `FR39`, `BR-12` | `US-15`, `US-39`, `US-51` | **Task:** `T2.5`, `T3.1`
- **Primary Actor:** `Admin` or `Assistant` | **Secondary Actors:** `Student`, `Parent`, Email Service (`MailKit`)
- **Preconditions:** Active `Subscription` and `Installment` rows exist; hosting runs without an always-on background worker (`D-10`, `BR-12`).
- **Main Flow:**
  1. Actor opens the Finance Overdue page or Dashboard (on-request trigger, `BR-12`).
  2. System evaluates unpaid `Installment` rows with `DueDate < Today (Cairo)` and updates `Installment.Status` / `Subscription.Status` to `Overdue` idempotently.
  3. System displays the paginated overdue list with student, group, remaining amount, days overdue, and linked parent phone.
  4. Actor clicks **Send Reminders** (or individual **WhatsApp** action).
  5. System invokes `INotificationService` for in-app + email overdue reminders (`Part 4.9`) or opens a prefilled `https://wa.me/...` link (`FR39`, `D-08`).
- **Alternate / Exception Flows:**
  - **A1 (No Overdue Balances):** Page displays clean empty-state message.
  - **A2 (Missing Parent Phone for WhatsApp):** WhatsApp button is disabled with tooltip prompting phone update.
- **Postconditions:** Overdue statuses are current without requiring background daemons (`Part 5.7`), and reminders are dispatched.

---

## `UC-16` — Parent Views Child Progress & Exports Progress PDF
- **Related:** `FR6`, `FR18`, `FR28`, `FR43`, `NFR3` | `US-49`, `US-50`, `US-54` | **Task:** `T3.1`, `T3.2`
- **Primary Actor:** `Parent`
- **Preconditions:** `Parent` is signed in and linked to one or more `Student` records via `ParentStudent`.
- **Main Flow:**
  1. `Parent` opens their dashboard and selects a linked child.
  2. `IOwnershipService` verifies `ParentStudent` linkage (`BR-04`, `BR-07`).
  3. System displays read-only (`D-03`) child progress: enrolled groups, attendance rate & log, graded assignments with teacher feedback, quiz results, gradebook summary, and payment dues.
  4. `Parent` clicks **Download Progress Report PDF**.
  5. System verifies linkage again and calls `IPdfService` (`T3.2`) to return a formatted Arabic/English Progress Report PDF.
- **Alternate / Exception Flows:**
  - **A1 (Unlinked Student ID in URL):** `Parent` alters query/route `studentId`; `IOwnershipService` rejects immediately with `403 Forbidden` (`BR-07`, `NFR3`).
  - **A2 (No Linked Children Yet):** Dashboard shows an informative empty state instructing the parent to contact center administration.
- **Postconditions:** Parent gains full visibility into linked child's progress with zero academic mutation or cross-family leakage.

---

## `UC-17` — Compute Student Risk Score
- **Related:** `FR44`, `FR36`, `FR48`, `NFR9` | `US-19`, `US-34` | **Task:** `T3.3`
- **Primary Actor:** `Admin` or `Teacher` (own groups) | **Secondary Actor:** `IAiService` (`Local` or `Advanced`)
- **Preconditions:** Center has students with attendance, grades, assignments, and/or subscription records.
- **Main Flow:**
  1. Actor opens **AI Insights** (or clicks **Refresh Risk Scores**).
  2. System scopes target students (`Admin`: all active students; `Teacher`: students in own groups, `BR-04`).
  3. For each student, system invokes `IAiService.ComputeRiskAsync(studentId)` using anonymized metrics (`Part 6.1`):
     - Attendance absence/late rate over last N sessions (default weight `30`)
     - Grade trend over last 3 vs. previous 3 grades (default weight `30`)
     - Share of missed past-deadline assignments (default weight `20`)
     - Overdue payment ratio (default weight `20`)
  4. Service computes score `0–100`, maps `RiskLevel` (`Low < 35`, `Medium 35–64`, `High >= 65`), builds human-readable reason strings, saves `StudentRiskSnapshot`, and logs `AiRequestLog` (zero PII, `BR-17`).
  5. If a student newly enters `High` risk, system notifies `Admin` and the group's `Teacher` via `INotificationService` (`Part 4.9`).
  6. UI displays the `AI Mode` badge (`Local` / `Advanced`) and sorted risk table with reasons.
- **Alternate / Exception Flows:**
  - **A1 (Insufficient Data):** Student has too few sessions/grades; service returns `"Not enough data"` instead of a misleading score (`Part 6.1`).
  - **A2 (Advanced Provider Error / Missing Key):** System automatically falls back to `Local` mode and logs fallback in `AiRequestLog` (`BR-17`).
- **Postconditions:** Explainable `StudentRiskSnapshot` records are saved and displayed offline-first with zero PII sent externally.

---

## `UC-18` — Generate Draft Questions from Lecture Text
- **Related:** `FR46`, `FR23`, `FR48`, `NFR9` | `US-29` | **Task:** `T3.3`, `T2.4`
- **Primary Actor:** `Teacher` | **Secondary Actor:** `IAiService` (`Local` or `Advanced`)
- **Preconditions:** `Teacher` owns a `Course`/`Topic` and has source lecture text (non-PII instructional content).
- **Main Flow:**
  1. In the Question Bank / Quiz Builder, `Teacher` opens **AI Question Generator**, selects `TopicId`, question count, and pastes lecture text.
  2. System invokes `IAiService.GenerateQuestionsAsync(text, count, topicId)` (checking `BR-17`: no student personal data sent).
  3. In `Local` mode, system extracts key sentences, masks key terms to produce draft `MCQ` items (with 3 distractors from other text terms) and `True/False` drafts (`Part 6.1`); in `Advanced` mode, calls LLM with `Local` fallback.
  4. System writes an `AiRequestLog` entry and displays the draft questions in an editable review list (`IsAiGenerated = true`).
  5. `Teacher` edits, removes, or approves questions and clicks **Save Selected to Question Bank**.
- **Alternate / Exception Flows:**
  - **A1 (Text Too Short / No Key Terms):** System informs the teacher to provide longer instructional text rather than saving junk questions.
  - **A2 (Advanced Mode Timeout/Failure):** Falls back seamlessly to `Local` generator (`BR-17`) and notifies UI via `AI Mode` status.
- **Postconditions:** Only teacher-reviewed and approved questions are saved to the `Question Bank`.

---

## `UC-19` — Publish Announcement
- **Related:** `FR38`, `FR36`, `FR37` | `US-18`, `US-35` | **Task:** `T3.1`
- **Primary Actor:** `Admin` or `Teacher` | **Secondary Actors:** Target Users, Email Service (`MailKit`)
- **Preconditions:** Actor is authenticated (`Admin` may target `Center`, `Group`, or `Role`; `Teacher` may target own `Group`s only, `BR-04`).
- **Main Flow:**
  1. Actor opens **Create Announcement**, enters `Title`, `Body`, selects `AnnouncementAudience` (`Center`, `Group`, or `Role`), target selector, and optional `SendEmail` flag.
  2. System validates authorization (teachers restricted to own groups, `BR-04`).
  3. Inside one transaction, system saves the `Announcement` row and calls `INotificationService` to generate in-app `Notification` rows for every active recipient in the target audience (`Part 4.9`).
  4. If `SendEmail` is checked, `IEmailSender` dispatches emails to targeted users.
- **Alternate / Exception Flows:**
  - **A1 (Teacher Targets Foreign Group):** Service detects group ownership mismatch and returns `403 Forbidden` (`BR-07`).
  - **A2 (Empty Audience):** Target group/role currently has zero active users; system warns before/after publishing.
- **Postconditions:** `Announcement` is recorded and targeted users see the notification in their bell menu.

---

## `UC-20` — Export Database Backup
- **Related:** `FR52`, `FR50`, `NFR5`, `NFR2` | `US-22` | **Task:** `T3.2`
- **Primary Actor:** `Admin`
- **Preconditions:** Signed-in user holds `Admin` role (`D-03`); center runs on shared hosting (`D-10`, `Part 5.7`).
- **Main Flow:**
  1. `Admin` navigates to `/Backup` and clicks **Export Backup**.
  2. System verifies `[Authorize(Roles = "Admin")]` and `[ValidateAntiForgeryToken]` (POST action, `Part 13.2`).
  3. System generates a consistent export package (database table/SQL/JSON-zip export compatible with shared hosting limits, `Part 5.7`) excluding secret configuration keys (`Part 10.5`).
  4. System logs the backup export event in `AuditLog` (`FR50`) and streams the archive file securely to the `Admin`'s browser.
- **Alternate / Exception Flows:**
  - **A1 (Non-Admin Request):** Any other role attempting `/Backup` receives `403 Forbidden`.
  - **A2 (Export Error):** Exception is logged via `ILogger` without leaking connection strings or stack traces; user sees a safe error notice.
- **Postconditions:** Downloadable backup artifact is delivered to `Admin` and the export action is audited.
