# Data Flow Diagrams (DFD) — Context, Level 1, and Level 2

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Consistent With:** Appendix A (`FR1`–`FR54`), Appendix C (Data Entities), Business Rules `BR-01`–`BR-18`, and Part 7.3 Statuses.

---

## 1. Context Level DFD (Level 0)

The Context Diagram establishes the single-center system boundary (`CenterId = 1`) and all data exchanges between the platform and its **6 human external entities** (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`, `Visitor`) plus **3 external/system entities** (`Email Service`, `Payment Gateway`, `AI Provider`).

![DFD Level 0 — Context Diagram](diagrams/dfd-00-context.png)

- **Mermaid Source:** [dfd-00-context.mmd](diagrams/dfd-00-context.mmd)
- **Vector Image:** [dfd-00-context.svg](diagrams/dfd-00-context.svg)

---

## 2. DFD Level 1 — System Functional Decomposition

Level 1 decomposes `0.0` into **8 balanced processes** (`1.0`–`8.0`) operating over **8 logical data stores** (`D1`–`D8`) aligned with Appendix C entities:

| Process ID | Process Name | Key Inputs | Key Outputs | Primary Data Stores |
|---|---|---|---|---|
| **`1.0`** | Access, Identity & Governance | Login/reset requests, `RegistrationRequest`, Center config, Assistant permissions | Auth cookie, role redirect, approval/rejection, `AuditLog` entries | `D1`, `D7` |
| **`2.0`** | People, Groups & Scheduling | Student/Parent/Teacher/Assistant profiles, `AcademicTerm`, `Course`, `Room`, `GroupSchedule`, Enrollment, Reschedule | Student QR ID, conflict-checked schedules, `Scheduled`/`Rescheduled`/`Cancelled` sessions, `Active` enrollments, `WaitlistEntry` | `D1`, `D2` |
| **`3.0`** | Attendance, Lectures & Assignments | Manual/QR attendance, `Lecture` files/links, `Assignment` defs, student `Submission` & grades | `Attendance` records, group materials, `Submitted`/`Graded` submissions (`IsLate`), absence & grade alerts | `D2`, `D3`, `D6`, `D7` |
| **`4.0`** | Assessment & Gradebook | `Topic`s, `Question Bank`, `Quiz` settings, `QuizAttempt` answers, manual `Written` scores | Timed quizzes, `Submitted`/`AutoSubmitted`/`Graded` attempts, exam analytics, unified `Gradebook` | `D2`, `D3`, `D4`, `D6`, `D7` |
| **`5.0`** | Finance & Billing | `SubscriptionPlan`, discounts, offline/online `Payment`s, gateway webhooks, overdue queries, `Expense` & `TeacherPayRule` | `Subscription`/`Installment` balances, `Completed`/`Failed`/`Refunded` payments, PDF `Receipt`s, P&L & payouts | `D2`, `D5`, `D6`, `D7` |
| **`6.0`** | Notifications & Announcements | `Announcement` definitions, Part 4.9 domain triggers | In-app `Notification` rows, SMTP email payloads, prefilled `wa.me` links | `D1`, `D6` |
| **`7.0`** | Portals, Reports & Backup | Dashboard queries, PDF/Excel report requests, Parent Progress PDF request, Backup request, Public site queries | 5 role dashboards, PDF/Excel exports, Progress PDF, public catalog, backup archive | `D1`–`D8` (read-only) |
| **`8.0`** | AI Insights & Study Support | Risk score refresh, lecture text, draft MCQ prompt, student weak-topic query | `StudentRiskSnapshot` (`Low`/`Medium`/`High`), summaries, draft MCQs, study plans, `AiRequestLog` | `D2`–`D5`, `D8` |

![DFD Level 1 — System Overview](diagrams/dfd-01-level1.png)

- **Mermaid Source:** [dfd-01-level1.mmd](diagrams/dfd-01-level1.mmd)
- **Vector Image:** [dfd-01-level1.svg](diagrams/dfd-01-level1.svg)

---

## 3. DFD Level 2 — Finance (`5.0` Decomposition)

Decomposes Process `5.0 Finance & Billing` into **6 sub-processes** (`5.1`–`5.6`), highlighting:
- Non-negative `NetAmount` validation (`BR-09`) and `decimal(18,2)` precision (`BR-08`)
- Offline overpayment prevention (`Amount <= Remaining`) + `RowVersion` optimistic concurrency (`BR-10`)
- Online `Pending → Completed | Failed` flow with HMAC verification and `ProviderTransactionId` idempotency (`BR-11`)
- On-request `Overdue` evaluation (`DueDate < CairoToday`) for shared hosting without background daemons (`BR-12`, `D-10`)
- Mandatory `AuditLog` recording (`BR-16`), `INotificationService` receipt/overdue alerts (`Part 4.9`), and `QuestPDF` receipt generation.

![DFD Level 2 — Finance](diagrams/dfd-02-finance.png)

- **Mermaid Source:** [dfd-02-finance.mmd](diagrams/dfd-02-finance.mmd)
- **Vector Image:** [dfd-02-finance.svg](diagrams/dfd-02-finance.svg)

---

## 4. DFD Level 2 — Assessment (`4.0` Decomposition)

Decomposes Process `4.0 Assessment & Gradebook` into **6 sub-processes** (`4.1`–`4.6`), highlighting:
- `Topic`-tagged `Question Bank` (`MCQ`, `TrueFalse`, `Written`) with optional zero-PII AI draft generation (`FR46`, `BR-17`)
- Quiz publication and structural lock once attempts exist (`BR-18`)
- Server-enforced attempt window, `MaxAttempts`, AJAX autosave (`InProgress`), and timeout auto-submit (`AutoSubmitted`, `BR-05`, `D-19`)
- Objective auto-grading (`MCQ`/`TrueFalse`) vs. `PendingManualGrade` queue for `Written` answers (`BR-06`)
- `RowVersion` concurrency (`BR-10`), `AuditLog` on grade edits (`BR-16`), exam analytics (`FR27`), and unified `Gradebook` (`FR28`).

![DFD Level 2 — Assessment](diagrams/dfd-02-assessment.png)

- **Mermaid Source:** [dfd-02-assessment.mmd](diagrams/dfd-02-assessment.mmd)
- **Vector Image:** [dfd-02-assessment.svg](diagrams/dfd-02-assessment.svg)
