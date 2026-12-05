# Activity Diagrams (3 Core Workflows)

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Consistent With:** `docs/03-requirements/use-cases.md` (`UC-02`, `UC-08`, `UC-09`, `FR3`, `FR13`, `FR22`), Business Rules `BR-02`, `BR-04`, `BR-07`, `BR-10`, `BR-15`, `BR-16`, Decisions `D-09`, `D-17`, `D-18`, and Part 7.3 Statuses.

---

## 1. Activity Diagram 1 — Public Registration Request & Admin Approval (`UC-02`)

Shows swimlanes across `Visitor`, `System`, and `Admin`: anonymous form submission (`RegistrationRequestStatus.Pending`), unique email enforcement (`D-09`), `Admin` role assignment and decision (`Pending → Approved | Rejected`), transactional `ApplicationUser` + role profile creation, and password-setup / outcome email dispatch via `MailKit` (`FR37`).

![Activity Diagram 1 — Registration Request](diagrams/act-01-registration-request.png)

- **Mermaid Source:** [act-01-registration-request.mmd](diagrams/act-01-registration-request.mmd)
- **Vector Image:** [act-01-registration-request.svg](diagrams/act-01-registration-request.svg)

---

## 2. Activity Diagram 2 — Assignment Submit and Grade (`UC-08` & `UC-09`)

Shows swimlanes across `Student`, `System`, and `Teacher`: Cairo-time deadline display (`D-17`), active group enrollment check (`BR-04`), file extension/MIME/size validation & randomized storage (`BR-15`), `IsLate` flagging (`D-18`), `NotSubmitted → Submitted → Graded` progression, `RowVersion` concurrency protection (`BR-10`), `AuditLog` on grade edits (`BR-16`), `Gradebook` update, and student/parent notifications (`Part 4.9`).

![Activity Diagram 2 — Assignment Submit and Grade](diagrams/act-02-assignment-submit-grade.png)

- **Mermaid Source:** [act-02-assignment-submit-grade.mmd](diagrams/act-02-assignment-submit-grade.mmd)
- **Vector Image:** [act-02-assignment-submit-grade.svg](diagrams/act-02-assignment-submit-grade.svg)

---

## 3. Activity Diagram 3 — Session Reschedule, Cancel, and Makeup (`FR13`, `US-12`)

Shows swimlanes across `Admin` and `System`: choosing `Reschedule`, `Cancel Only`, or `Cancel + Add Makeup` for a `Scheduled` session; running `IConflictChecker` across `Teacher`, `Room`, and `Active` enrolled `Student`s (`BR-02`); transitioning `SessionStatus` (`Scheduled → Rescheduled | Cancelled`) and optionally creating a `Scheduled` makeup `Session` (`IsMakeup = true`); and notifying affected students, linked parents, and the teacher via `INotificationService` (`Part 4.9`).

![Activity Diagram 3 — Session Reschedule](diagrams/act-03-session-reschedule.png)

- **Mermaid Source:** [act-03-session-reschedule.mmd](diagrams/act-03-session-reschedule.mmd)
- **Vector Image:** [act-03-session-reschedule.svg](diagrams/act-03-session-reschedule.svg)
