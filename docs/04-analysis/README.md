# System Analysis and Behavior Models (`docs/04-analysis/`)

> **Task:** T1.3 — System Analysis and Behavior Models  
> **Phase:** Phase 1 — Plan and Design  
> **Track:** DEPI (Digital Egypt Pioneers Initiative) — Full Stack .NET  
> **Upstream Inputs:** `docs/01-planning/*` (`T1.1`), `docs/03-requirements/*` (`T1.2`), `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 2, 4, 7, 9, Appendices A & C)  
> **Handoff To:** `T1.4` (Architecture & Database Design), `T3.4` (Testing & QA), `T3.5` (Final Documentation)

---

## 1. Purpose

This directory translates the finalized requirements (`FR1`–`FR54`, `NFR1`–`NFR10`, `BR-01`–`BR-18`, and `UC-01`–`UC-20`) into formal **structured and object-oriented behavior models** for the **Smart Educational Center Management Platform** (`CenterId = 1`). All diagrams use the exact domain glossary and Part 7.3 status enums so downstream architecture (`T1.4`), implementation (`T2.1`–`T3.3`), and verification (`T3.4`) share one unambiguous behavioral baseline.

---

## 2. Deliverables Index

| Deliverable | Markdown Document | Mermaid Source(s) & Exported Images (`diagrams/`) |
|---|---|---|
| **1. Problem Statement & Objectives (Analysis View)** | [problem-and-objectives.md](problem-and-objectives.md) | — *(AS-IS / TO-BE breakdown, operational constraints, glossary & status baseline)* |
| **2. Use Case Diagram & Actor Descriptions** | [use-case-diagram.md](use-case-diagram.md) | `uc-01-system-use-cases` (`.mmd`, `.svg`, `.png`) |
| **3. Data Flow Diagrams (Context, Level 1, Level 2 Finance & Assessment)** | [dfd.md](dfd.md) | `dfd-00-context`, `dfd-01-level1`, `dfd-02-finance`, `dfd-02-assessment` (`.mmd`, `.svg`, `.png`) |
| **4. Sequence Diagrams (6 Core Workflows)** | [sequence-diagrams.md](sequence-diagrams.md) | `seq-01-login-roles`, `seq-02-enroll-waitlist`, `seq-03-attendance-qr`, `seq-04-quiz-attempt-autograde`, `seq-05-payment-receipt`, `seq-06-risk-score` (`.mmd`, `.svg`, `.png`) |
| **5. Activity Diagrams (3 Key Processes)** | [activity-diagrams.md](activity-diagrams.md) | `act-01-registration-request`, `act-02-assignment-submit-grade`, `act-03-session-reschedule` (`.mmd`, `.svg`, `.png`) |
| **6. State Diagrams (4 Core Stateful Entities)** | [state-diagrams.md](state-diagrams.md) | `state-01-quiz-attempt`, `state-02-subscription-payment`, `state-03-session`, `state-04-assignment-submission` (`.mmd`, `.svg`, `.png`) |

---

## 3. Canonical Glossary & Part 7.3 Status Alignment

Every diagram in `docs/04-analysis/` strictly uses the following domain terms and enum state names:

| Domain Concept / Entity | Exact Enum / Status Values (Part 7.3) | Key Governing Rules |
|---|---|---|
| **Human Roles (`RoleName`)** | `Admin`, `Teacher`, `Assistant`, `Student`, `Parent` *(plus unauthenticated `Visitor`)* | `D-03`, `BR-04`, `BR-07`, `BR-14` |
| **System Actors** | `Email Service` (`MailKit` / `IEmailSender`), `Payment Gateway` (`Paymob Sandbox / Mock` / `IPaymentGateway`), `AI Provider` (`Local` / optional `Advanced` via `IAiService`) | `D-05`, `D-07`, `D-08`, `BR-11`, `BR-17` |
| **`RegistrationRequest`** | `Pending`, `Approved`, `Rejected` | `FR3`, `D-09` (unique email) |
| **`Enrollment`** | `Active`, `Dropped`, `Transferred` | `BR-01` (capacity), `BR-02` (conflicts) |
| **`WaitlistEntry`** | `Waiting`, `Promoted` | `BR-01` (FIFO by `Position`) |
| **`Session`** | `Scheduled`, `Held`, `Cancelled`, `Rescheduled` *(+ `IsMakeup` flag)* | `FR12`, `FR13`, `BR-02` |
| **`Attendance`** | `Present`, `Absent`, `Late`, `Excused` | `BR-03` (1 row per `(StudentId, SessionId)`), `D-20` |
| **`AssignmentSubmission`** | `NotSubmitted`, `Submitted` *(with `IsLate` flag)*, `Graded` | `FR22`, `D-18`, `BR-10`, `BR-15` |
| **`Quiz`** | `Draft`, `Published`, `Closed` | `FR24`, `BR-18` (locked once attempts exist) |
| **`QuizAttempt`** | `InProgress`, `Submitted`, `AutoSubmitted`, `Graded` *(written items hold `PendingManualGrade` before `Graded`)* | `BR-05`, `BR-06`, `BR-10`, `D-19` |
| **`Subscription`** | `Active`, `Paid`, `Overdue`, `Cancelled` | `FR29`, `BR-08`, `BR-09`, `BR-12` |
| **`Installment`** | `Pending`, `PartiallyPaid`, `Paid`, `Overdue` | `FR30`, `BR-08`, `BR-12` |
| **`Payment`** | `Pending`, `Completed`, `Failed`, `Refunded` *(Methods: `Cash`, `Transfer`, `Wallet`, `Online`)* | `BR-08`, `BR-10`, `BR-11`, `D-16` |
| **`StudentRiskSnapshot`** | `RiskLevel`: `Low` (`< 35`), `Medium` (`35–64`), `High` (`>= 65`); `AI Mode`: `Local`, `Advanced` | `FR44`, `FR48`, `BR-17`, `NFR9` |

---

## 4. Handoff Notes

- **To `T1.4` (Architecture & Database Design — `docs/05-design/*`):**
  - Map the 8 DFD data stores (`D1`–`D8`) and state-diagram transitions directly to Appendix C entities, `Enums` (zero free-text status columns), `RowVersion` concurrency tokens (`Payment`, `Grade`, `QuizAttempt`, `AssignmentSubmission`), and BLL service contracts (`IConflictChecker`, `IOwnershipService`, `INotificationService`, `IAuditService`, `IPdfService`, `IPaymentGateway`, `IAiService`, `IEmailSender`).
  - Ensure all behavioral paths in `seq-01`–`seq-06` and `act-01`–`act-03` remain strictly 3-tier (`Controller → BLL Service Interface → DbContext/DAL`) with single-commit `SaveChangesAsync()` per use case (`Part 13.2`).
- **To `T3.4` (Testing & Quality Assurance — `docs/08-testing/*`):**
  - Derive negative, concurrency, and security test cases directly from the `alt`/`opt` guard branches in `seq-01`–`seq-06`, the decision nodes in `act-01`–`act-03`, and invalid state-transition guards in `state-01`–`state-04` (e.g., overpayment rejection, double-submit idempotency, HMAC replay, inactive user login, IDOR `403`, and AI `Local` fallback).
- **To `T3.5` (Final Documentation & Delivery — `docs/09-final/*`):**
  - Reuse exported `.png`/`.svg` artifacts in `docs/04-analysis/diagrams/` for the final technical manual and DEPI graduation presentation.
