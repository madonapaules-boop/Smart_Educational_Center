# State Diagrams (4 Core Stateful Entities)

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Status Consistency:** All state names match **Part 7.3** DAL enums verbatim (`AttemptStatus`, `SubscriptionStatus`, `InstallmentStatus`, `PaymentStatus`, `SessionStatus`, `SubmissionStatus`). Never store statuses as magic strings (`Part 13.1`).

---

## 1. State Diagram 1 — Quiz Attempt (`AttemptStatus`)

Models the lifecycle of a student's `QuizAttempt` (`InProgress`, `Submitted`, `AutoSubmitted`, `Graded`) alongside server deadline enforcement (`BR-05`, `D-19`), objective auto-grading (`BR-06`), `PendingManualGrade` resolution for `Written` questions, and `RowVersion` / `AuditLog` guards (`BR-10`, `BR-16`). *(Note: the parent `Quiz` entity follows `QuizStatus`: `Draft → Published → Closed`, locking edits once attempts exist per `BR-18`.)*

![State Diagram 1 — Quiz Attempt](diagrams/state-01-quiz-attempt.png)

- **Mermaid Source:** [state-01-quiz-attempt.mmd](diagrams/state-01-quiz-attempt.mmd)
- **Vector Image:** [state-01-quiz-attempt.svg](diagrams/state-01-quiz-attempt.svg)

---

## 2. State Diagram 2 — Subscription, Installment, and Payment (`SubscriptionStatus`, `InstallmentStatus`, `PaymentStatus`)

Models the three coupled financial state machines in one synchronized view:
- **`SubscriptionStatus`:** `Active`, `Paid`, `Overdue`, `Cancelled`
- **`InstallmentStatus`:** `Pending`, `PartiallyPaid`, `Paid`, `Overdue`
- **`PaymentStatus`:** `Pending`, `Completed`, `Failed`, `Refunded`

Includes on-request overdue transitions (`BR-12`), overpayment prevention (`BR-08`), idempotent HMAC webhook settlement (`BR-11`), and compensating refund rows (`D-16`).

![State Diagram 2 — Subscription & Payment](diagrams/state-02-subscription-payment.png)

- **Mermaid Source:** [state-02-subscription-payment.mmd](diagrams/state-02-subscription-payment.mmd)
- **Vector Image:** [state-02-subscription-payment.svg](diagrams/state-02-subscription-payment.svg)

---

## 3. State Diagram 3 — Session (`SessionStatus`)

Models the lifecycle of a `Session` (`Scheduled`, `Held`, `Cancelled`, `Rescheduled`), including automatic term generation (`FR12`), transition to `Held` upon attendance capture, conflict-checked rescheduling (`BR-02`), cancellation with optional makeup `Session` creation (`IsMakeup = true`), and Part 4.9 stakeholder notifications.

![State Diagram 3 — Session](diagrams/state-03-session.png)

- **Mermaid Source:** [state-03-session.mmd](diagrams/state-03-session.mmd)
- **Vector Image:** [state-03-session.svg](diagrams/state-03-session.svg)

---

## 4. State Diagram 4 — Assignment Submission (`SubmissionStatus`)

Models the lifecycle of an `AssignmentSubmission` (`NotSubmitted`, `Submitted`, `Graded`) with `IsLate` calculation (`SubmittedAt > DueDate`, `D-18`), optional pre-grade resubmission (`Part 4.7`), `RowVersion` optimistic concurrency (`BR-10`), `AuditLog` tracking on grade changes (`BR-16`), and student/parent result notifications (`Part 4.9`).

![State Diagram 4 — Assignment Submission](diagrams/state-04-assignment-submission.png)

- **Mermaid Source:** [state-04-assignment-submission.mmd](diagrams/state-04-assignment-submission.mmd)
- **Vector Image:** [state-04-assignment-submission.svg](diagrams/state-04-assignment-submission.svg)
