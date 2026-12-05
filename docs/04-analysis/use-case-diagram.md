# Use Case Diagram and Actor Descriptions

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Consistent With:** `docs/03-requirements/stakeholder-analysis.md`, `docs/03-requirements/use-cases.md` (`UC-01`–`UC-20`), `FR1`–`FR54` (Appendix A), Business Rules `BR-01`–`BR-18`.

---

## 1. System Use Case Diagram

![Smart Educational Center Use Case Diagram](diagrams/uc-01-system-use-cases.png)

- **Mermaid Source:** [uc-01-system-use-cases.mmd](diagrams/uc-01-system-use-cases.mmd)
- **Vector Image:** [uc-01-system-use-cases.svg](diagrams/uc-01-system-use-cases.svg)

---

## 2. Actor Descriptions

### 2.1 Human Roles (`RoleName` + `Visitor`)

| Actor | Role Type | Description & Responsibilities | Key Access Scope & Constraints | Primary Use Cases (`UC-01`–`UC-20`) |
|---|---|---|---|---|
| **`Admin`** | Primary Internal (`Admin` role) | Owns or manages the single tutoring center (`CenterId = 1`). Configures center branding/currency, approves/rejects registration requests, manages users/permissions, builds academic terms/courses/rooms/groups/schedules, handles enrollments & waitlists, oversees finance/expenses/payouts, inspects `AuditLog`, reviews center-wide AI Risk Insights, and exports database backups. | Full center-wide administrative authority (`D-03`); every sensitive action (`Grade`, `Payment`/refund, soft-delete) writes `AuditLog` (`BR-16`). | `UC-01`–`UC-04`, `UC-13`, `UC-15`, `UC-17`, `UC-19`, `UC-20` |
| **`Teacher`** | Primary Internal (`Teacher` role) | Subject instructor delivering classes for assigned `Group`s. Takes manual/QR attendance, uploads `Lecture` files/links, creates and grades `Assignment`s, maintains `Topic`s and the `Question Bank`, builds/publishes `Quiz / Exam` assessments, manually grades `Written` answers, inspects exam analytics & `Gradebook`, posts group announcements, and uses AI summary/question/risk tools. | Strictly isolated to **own groups** (`Group.TeacherId`, `BR-04`, `BR-07`); cannot edit published quizzes once attempts exist (`BR-18`). | `UC-01`, `UC-05`, `UC-06`, `UC-07`, `UC-09`, `UC-10`, `UC-12`, `UC-17`, `UC-18`, `UC-19` |
| **`Assistant`** | Primary Internal (`Assistant` role) | Front-desk operational staff supporting door check-in, quick student/due lookup, offline fee collection, PDF receipt issuance, and overdue reminder follow-up (`wa.me` / email). | Every action gated by `Admin`-configured permission flags (`CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents` — `BR-14`); denied paths return `403`. | `UC-01`, `UC-05`, `UC-06`, `UC-13`, `UC-15` |
| **`Student`** | Primary End User (`Student` role) | Enrolled learner accessing personal weekly schedule, QR ID card, enrolled group lectures, deadline-tracked assignment submissions, timed online quizzes, grades/attendance history, online fee payment, notifications, feedback survey, and personalized AI study plan. | Strictly isolated to **own records** and **`Active` enrolled groups** (`BR-04`, `BR-07`); minor PII never leaves the server to external LLMs (`D-14`, `BR-17`). | `UC-01`, `UC-06`, `UC-07`, `UC-08`, `UC-11`, `UC-14` |
| **`Parent`** | Primary External (`Parent` role) | Guardian financially and academically supervising one or more minor students linked via `ParentStudent`. Monitors attendance, grades, and teacher feedback, downloads official Student Progress Report PDFs, receives absence/due alerts, and pays dues online with PDF receipts. | **Read-only** on academic data + **online payment** for **`ParentStudent`-linked children only** (`D-03`, `BR-04`, `BR-07`, `NFR3`). | `UC-01`, `UC-05` *(alert recipient)*, `UC-14`, `UC-16` |
| **`Visitor`** | Unauthenticated External | Prospective student or parent browsing public center information (courses, teachers, public schedule, contact details) and submitting a `RegistrationRequest`. | `[AllowAnonymous]` public routes only (`FR54`); zero access to private student, grade, or financial records (`NFR3`). | `UC-02` *(initiates `RegistrationRequest`)* |

### 2.2 External / System Actors

| System Actor | Integration Contract | Responsibility & Behavioral Role | Fallback & Reliability Rules | Linked Use Cases |
|---|---|---|---|---|
| **`Email Service`** (`MailKit` SMTP) | `IEmailSender` | Delivers password-reset tokens (`FR1`), registration approval/rejection outcomes (`FR3`), session schedule changes (`FR13`), child absence alerts (`FR19`, `D-20`), graded notifications, payment receipts (`FR31`), overdue reminders (`FR32`), and announcements (`FR38`). | Email failures are logged via `ILogger` and never roll back committed attendance or payment transactions (`UC-05` A2, `Part 13.2`). | `UC-01`, `UC-02`, `UC-05`, `UC-09`, `UC-12`, `UC-13`, `UC-14`, `UC-15`, `UC-19` |
| **`Payment Gateway`** (`Paymob Sandbox` / `Mock` Adapter) | `IPaymentGateway` | Creates online payment intents (`CreatePaymentIntentAsync`), hosts sandbox/mock checkout, and dispatches transaction webhook callbacks signed with HMAC. | Switchable to local **Mock Adapter** for offline demo (`D-07`); webhook verifies HMAC signature and `ProviderTransactionId` idempotency (`BR-11`). | `UC-14` |
| **`AI Provider`** (`Local` Engine / Optional `Gemini LLM`) | `IAiService` | Computes explainable 0–100 `Risk Score` (`StudentRiskSnapshot`), extractive lecture summaries, draft `MCQ`/`TrueFalse` questions (`IsAiGenerated = true`), and weak-topic study plans. | Defaults to 100% offline **`Local`** mode (`D-05`, `D-06`); `Advanced` mode strips all student PII and falls back transparently to `Local` on failure (`BR-17`, `NFR9`). | `UC-17`, `UC-18` *(plus `FR45`, `FR47`)* |

---

## 3. Key `«include»` and `«extend»` Relationships

- **`«include» Check Schedule Conflicts` (`IConflictChecker`):** Mandatory inside Group/Schedule creation (`UC-03`), Student Enrollment (`UC-04`), and Session Reschedule/Makeup (`FR13`) to uphold `BR-02` (no overlapping `Teacher`, `Room`, or `Student` slots).
- **`«extend» Manage Waitlist Queue`:** Triggered during enrollment (`UC-04`) when `Active` count equals `Group.Capacity` (`BR-01`) or when a `Dropped`/`Transferred` enrollment opens a seat for FIFO promotion (`Waiting → Promoted`).
- **`«include»` / `«extend» Send In-App / Email / `wa.me` Notification (`INotificationService`):** Included across registration decisions, session changes, grading, payments, overdue reminders, and announcements; extended conditionally when manual attendance marks `Absent` (`D-20`) or Risk Score transitions into `High` (`Part 4.9`).
- **`«extend» Fallback to Local AI Mode`:** Triggered whenever `AI Mode = Advanced` encounters a missing key, timeout, or provider error (`BR-17`), ensuring uninterrupted academic demos (`D-05`).
