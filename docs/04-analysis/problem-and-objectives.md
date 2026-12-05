# Problem Statement and Objectives (System Analysis View)

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Scope:** Single Egyptian Tutoring Center (`CenterId = 1`, Decisions `D-01`, `D-02`)  
> **Alignment:** Consistent with `docs/01-planning/project-proposal.md` (`T1.1`), `docs/03-requirements/requirements-specification.md` (`T1.2`), Business Rules `BR-01`–`BR-18`, and Part 7.3 statuses.

---

## 1. Analytical Problem Statement (AS-IS vs. Root Causes)

Traditional small and medium Egyptian tutoring centers (*Sanater*) run mission-critical academic, operational, and financial workflows across **disconnected manual tools**: paper door-check registers, standalone Excel gradebooks, handwritten fee/payout notebooks, and informal WhatsApp chat groups.

From a **systems analysis perspective**, these operational symptoms stem from five structural defects:

| Operational Symptom (AS-IS) | Structural / Analytical Root Cause | Impacted Stakeholders | Resulting Failure Mode |
|---|---|---|---|
| **Door queues & duplicate/missed attendance records** | Absence of a single authoritative `(StudentId, SessionId)` roster constraint (`BR-03`) and no fast student token scan | `Assistant`, `Teacher`, `Student`, `Parent` | Unenrolled students attend undetected; parents learn about absences weeks late (`D-20`) |
| **Room, teacher, and student schedule collisions** | No centralized scheduling data store or automated overlap check across `GroupSchedule` and `Session` records (`BR-02`) | `Admin`, `Teacher`, `Student` | Double-booked rooms, overloaded groups exceeding `Capacity` (`BR-01`), ad-hoc cancellations with missed notifications |
| **Broken learning & assessment loop** | Materials shared over ephemeral chat threads; paper quizzes require manual grading and manual Excel transcription | `Teacher`, `Student`, `Parent` | Lost files, unverified late homework (`IsLate`), zero server-enforced quiz timing, no topic-level analytics or unified `Gradebook` |
| **Fee leakage, overpayment & reconciliation delays** | Tuition plans, scholarships, installments, cash payments, and teacher payouts tracked in non-transactional notebooks | `Admin`, `Assistant`, `Parent`, `Teacher` | Calculation errors, duplicate/over-limit payments (`BR-08`), missing receipts, untracked overdue balances, zero `AuditLog` (`BR-16`) |
| **Reactive intervention & minor privacy risks** | No aggregated early-warning signals combining attendance, grade trends, homework misses, and dues; informal sharing lacks access isolation | `Admin`, `Teacher`, `Parent`, `Student` | At-risk students drop out unnoticed; minor student records risk exposure outside `ParentStudent` / group ownership (`BR-04`, `NFR3`) |

---

## 2. System Boundary & Analytical Constraints

To solve the above problems cleanly within a 5-developer DEPI graduation project (`0 EGP` budget) and standard ASP.NET shared hosting (`D-10`), system behavior is bounded by explicit architectural constraints:

1. **Single-Center Scope (`D-01`, `D-02`):** `CenterId` is fixed to `1` across center-scoped tables with no multi-tenant query filters or Platform Super Admin.
2. **Strict Role & Record Isolation (`D-03`, `BR-04`, `BR-07`, `BR-14`):** Five authenticated human roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) plus public `Visitor` access. Every by-ID action enforces role checks, granular `Assistant` permission flags, and `IOwnershipService` (teachers own groups only; students own records/enrolled groups only; parents are read-only + pay for `ParentStudent`-linked children only).
3. **No Always-On Background Daemons (`D-10`, `BR-12`):** Shared ASP.NET hosting cannot rely on persistent background workers; therefore, overdue installment/subscription transitions (`Overdue`) are evaluated **idempotently on request** when Finance/Dashboard views open.
4. **Transactional Integrity & Concurrency (`NFR4`, `BR-08`, `BR-10`, `BR-11`):** Financial mutations, quiz submissions, and grading run inside single BLL database transactions with `decimal(18,2)` arithmetic, `RowVersion` optimistic concurrency (`Payment`, `Grade`, `QuizAttempt`, `AssignmentSubmission`), `AuditLog` tracking (`BR-16`), and HMAC-verified idempotent payment webhooks.
5. **Offline-First, Zero-PII Hybrid AI (`D-05`, `D-06`, `BR-17`, `NFR9`):** `IAiService` defaults to deterministic `Local` execution (zero API key/internet needed). Optional `Advanced` LLM calls strip all student PII (names, phones, emails, parent links) and fall back transparently to `Local` on timeout or error.

---

## 3. System Objectives (TO-BE Analysis View)

| Objective ID | Analytical Objective | Behavioral Capability & Mechanism | Mapped Requirements & Rules |
|---|---|---|---|
| **OBJ-1** | **Enforce Zero-Trust Role & Ownership Boundaries** | Centralize ASP.NET Identity cookie authentication, `IsActive`/`IsDeleted` checks, per-assistant flags, and record ownership before any read/write. | `FR1`–`FR4`, `NFR2`, `NFR3`, `BR-04`, `BR-07`, `BR-13`, `BR-14` |
| **OBJ-2** | **Guarantee Conflict-Free Academic Scheduling & Fair Enrollment** | Validate `Teacher`, `Room`, and `Student` overlaps via `IConflictChecker`; enforce `Group.Capacity` with FIFO `WaitlistEntry` queuing and automatic promotion; support session cancel/reschedule/makeup with multi-channel alerts. | `FR9`–`FR15`, `BR-01`, `BR-02`, `Part 4.9` |
| **OBJ-3** | **Provide Fast, Idempotent Attendance with Real-Time Parent Alerts** | Support both browser-camera QR check-in (JSON) and manual sheet upsert (`Present`/`Absent`/`Late`/`Excused`), enforcing 1 row per `(StudentId, SessionId)` and alerting linked parents immediately upon `Absent`. | `FR16`–`FR19`, `BR-03`, `BR-16`, `D-20` |
| **OBJ-4** | **Close the Digital Learning & Assessment Loop** | Deliver group-scoped `Lecture` resources, deadline-aware `Assignment` submissions (`IsLate`), reusable `Topic` `Question Bank`, timed `Quiz / Exam` engine (autosave, server deadline, auto-submit, objective auto-grade + manual written grade), analytics, and unified `Gradebook`. | `FR20`–`FR28`, `NFR4`, `BR-05`, `BR-06`, `BR-10`, `BR-15`, `BR-18`, `D-18`, `D-19` |
| **OBJ-5** | **Ensure Exact, Auditable Financial Operations & Parent Self-Service** | Compute `Subscription` net amounts (`decimal(18,2)`), split `Installment` rows, block overpayment, issue `QuestPDF` receipts, verify online payments via HMAC webhooks, evaluate `Overdue` on request, and optionally track `Expense` P&L and `TeacherPayRule` payouts. | `FR29`–`FR35`, `FR43`, `NFR4`, `NFR8`, `BR-08`–`BR-12`, `BR-16`, `D-07`, `D-16` |
| **OBJ-6** | **Deliver Explainable, Offline-First AI Early Warning & Study Support** | Compute weighted 0–100 `StudentRiskSnapshot` scores (`Low`/`Medium`/`High`) with human-readable reasons, extractive lecture summaries, teacher-reviewed draft questions, and weak-topic study plans—logged in `AiRequestLog` with zero external PII. | `FR44`–`FR48`, `NFR9`, `BR-17`, `D-05`, `D-06` |
| **OBJ-7** | **Streamline Multi-Channel Communication & Center Governance** | Unify in-app `Notification` bells (`INotificationService`), SMTP emails (`MailKit`), group/role/center `Announcement`s, prefilled `wa.me` reminders, bilingual AR (RTL) / EN (LTR) UX, `AuditLog`, and admin backup export. | `FR36`–`FR42`, `FR49`–`FR54`, `NFR5`–`NFR8`, `D-08`, `D-12`, `Part 4.9` |

---

## 4. Analysis View Summary (Part 4.9 Notification Triggers)

Because several sequence and activity diagrams (`seq-05`, `seq-06`, `act-01`, `act-02`, `act-03`) emit notifications, the behavioral models standardize the Part 4.9 trigger contract:

| Event Trigger | Calling BLL Service / Flow | Recipient(s) | Channel(s) |
|---|---|---|---|
| `RegistrationRequest` approved / rejected | Registration Approval (`act-01`) | Applicant (`Visitor` / new user) | Email (`MailKit`) |
| `Session` cancelled, rescheduled, or makeup added | Session Reschedule (`act-03`) | Enrolled `Student`s, linked `Parent`s, `Teacher` | In-App + Email (`MailKit`) |
| Student marked `Absent` | Manual Attendance (`UC-05`) | Linked `Parent`(s) | In-App + Email (`MailKit`) + `wa.me` link |
| `Lecture` uploaded / `Quiz` published / `Assignment` created | Content & Assessment (`UC-07`, `UC-10`) | Active enrolled `Student`s in `Group` | In-App (+ Email for assignment/announcement) |
| `AssignmentSubmission` or `QuizAttempt` graded | Grading (`act-02`, `UC-12`) | `Student` + linked `Parent`(s) | In-App + Email (`MailKit`) |
| `Payment` completed (offline or online webhook) | Finance (`seq-05`, `UC-14`) | `Student` + linked `Parent`(s) | In-App + Email (`MailKit`) + PDF `Receipt` |
| `Installment` / `Subscription` `Overdue` reminder | Finance Overdue (`UC-15`) | `Student` + linked `Parent`(s) | In-App + Email (`MailKit`) + `wa.me` link |
| Student newly enters `High` `RiskLevel` | AI Risk Score (`seq-06`) | `Admin` + group `Teacher`(s) | In-App |
