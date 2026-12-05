# Sequence Diagrams (6 Core Workflows)

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Consistent With:** `docs/03-requirements/use-cases.md`, Business Rules `BR-01`–`BR-18`, Part 4.9 Notification Triggers, Part 7.3 Statuses, and Part 13.2 (3-tier BLL transaction boundaries).

---

## 1. Sequence Diagram 1 — Login & Role-Based Access Control (`UC-01`)

Models authentication via ASP.NET Identity cookie auth (`IsDeleted = false`, `IsActive = true` per `BR-13`, lockout protection per `NFR2`) followed by downstream request authorization (`[Authorize(Roles = ...)]`, per-assistant flags per `BR-14`, and `IOwnershipService` record-level checks per `BR-04`/`BR-07`).

![Sequence Diagram 1 — Login & Roles](diagrams/seq-01-login-roles.png)

- **Mermaid Source:** [seq-01-login-roles.mmd](diagrams/seq-01-login-roles.mmd)
- **Vector Image:** [seq-01-login-roles.svg](diagrams/seq-01-login-roles.svg)

---

## 2. Sequence Diagram 2 — Enroll Student in a Group with Waitlist (`UC-04`)

Models `IConflictChecker` overlap detection (`BR-02`), `Group.Capacity` enforcement (`BR-01`), creation of `EnrollmentStatus.Active` vs. FIFO `WaitlistStatus.Waiting` entry, and the seat-release promotion path (`Active → Dropped | Transferred` promoting `Waiting → Promoted`).

![Sequence Diagram 2 — Enroll Student with Waitlist](diagrams/seq-02-enroll-waitlist.png)

- **Mermaid Source:** [seq-02-enroll-waitlist.mmd](diagrams/seq-02-enroll-waitlist.mmd)
- **Vector Image:** [seq-02-enroll-waitlist.svg](diagrams/seq-02-enroll-waitlist.svg)

---

## 3. Sequence Diagram 3 — Attendance Check-In by QR (`UC-06`)

Models browser-camera QR decoding by `Assistant` (`CanTakeAttendance`, `BR-14`) or `Teacher` (`BR-04`), active group enrollment verification (`BR-03`), idempotent duplicate scan handling (`AlreadyCheckedIn`), and single-insert `AttendanceStatus.Present` check-in (`SessionStatus.Scheduled → Held`).

![Sequence Diagram 3 — Attendance by QR](diagrams/seq-03-attendance-qr.png)

- **Mermaid Source:** [seq-03-attendance-qr.mmd](diagrams/seq-03-attendance-qr.mmd)
- **Vector Image:** [seq-03-attendance-qr.svg](diagrams/seq-03-attendance-qr.svg)

---

## 4. Sequence Diagram 4 — Take a Timed Quiz and Auto-Grade (`UC-11`)

Models attempt start/resume (`QuizStatus.Published`, `[StartAt, EndAt]`, `MaxAttempts`, `BR-05`), periodic AJAX autosave against the server deadline (`StartedAt + Duration`), late-save rejection, idempotent double-submit protection, `RowVersion` concurrency (`BR-10`), `Submitted` vs. `AutoSubmitted` (`D-19`), objective auto-grading (`MCQ`/`TrueFalse`, `BR-06`), and immediate `Graded` transition vs. `PendingManualGrade` for `Written` questions.

![Sequence Diagram 4 — Take Quiz & Auto-Grade](diagrams/seq-04-quiz-attempt-autograde.png)

- **Mermaid Source:** [seq-04-quiz-attempt-autograde.mmd](diagrams/seq-04-quiz-attempt-autograde.mmd)
- **Vector Image:** [seq-04-quiz-attempt-autograde.svg](diagrams/seq-04-quiz-attempt-autograde.svg)

---

## 5. Sequence Diagram 5 — Record a Payment and Generate PDF Receipt (`UC-13`)

Models transactional offline payment recording (`Cash`/`Transfer`/`Wallet`, `decimal(18,2)`), overpayment guard (`Amount <= Remaining`, `BR-08`), installment allocation (`Pending → PartiallyPaid | Paid`), `SubscriptionStatus` update (`Active → Paid`), shared-context `IAuditService` (`BR-16`) and `INotificationService` (`Part 4.9`) inside a single `SaveChangesAsync()` commit (`Part 13.2`), `RowVersion` optimistic concurrency (`BR-10`), and `IPdfService` (`QuestPDF`) receipt streaming.

![Sequence Diagram 5 — Record Payment & PDF Receipt](diagrams/seq-05-payment-receipt.png)

- **Mermaid Source:** [seq-05-payment-receipt.mmd](diagrams/seq-05-payment-receipt.mmd)
- **Vector Image:** [seq-05-payment-receipt.svg](diagrams/seq-05-payment-receipt.svg)

---

## 6. Sequence Diagram 6 — Risk Score Calculation (`UC-17`)

Models role-scoped student selection (`Admin`: all active; `Teacher`: own groups only, `BR-04`), zero-PII metric aggregation (absence/late rate `w=30`, grade trend `w=30`, missed assignments `w=20`, overdue ratio `w=20`), insufficient-data guard, offline-first `Local` formula vs. optional `Advanced` LLM with transparent `Local` fallback (`BR-17`, `D-05`), persistence of `StudentRiskSnapshot` (`Low`/`Medium`/`High`) + `AiRequestLog`, and Part 4.9 `High`-risk alerting.

![Sequence Diagram 6 — Risk Score Calculation](diagrams/seq-06-risk-score.png)

- **Mermaid Source:** [seq-06-risk-score.mmd](diagrams/seq-06-risk-score.mmd)
- **Vector Image:** [seq-06-risk-score.svg](diagrams/seq-06-risk-score.svg)
