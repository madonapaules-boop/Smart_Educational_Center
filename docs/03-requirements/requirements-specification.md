# Requirements Specification (FR & NFR) — Smart Educational Center Management Platform

> **Task:** T1.2 — Requirements Gathering  
> **Source Alignment:** Finalized from `SMART_CENTER_PROJECT_CONTEXT.md` Part 9 (Appendix A), Part 3.2 (Working Decisions), Part 4.8 (Business Rules), and Part 13 (Architecture Rules).  
> **Prioritization Rule (MoSCoW):** **M** = Must Have (27), **S** = Should Have (18), **C** = Could Have (9). If schedule pressure occurs, drop **Could** first, then **Should**; **Must** features form the mandatory Phase 2/3 core.

---

## 1. MoSCoW Distribution Summary

| Priority | Meaning | Count | Share | Delivery Policy |
|---|---|---|---|---|
| **Must (`M`)** | Non-negotiable core functionality required for MVP and DEPI acceptance | **27** | 50.0% | Fully implemented + automated/documented test in `T3.4` |
| **Should (`S`)** | High-value workflows expected for complete product quality | **18** | 33.3% | Implemented across Phases 1–3; deferred only after all `Could` items |
| **Could (`C`)** | Value-add enhancements if phase capacity allows | **9** | 16.7% | First to drop if timeline tightens; never delays `Must` gate |
| **Total** | **`FR1` – `FR54`** | **54** | **100%** | — |

---

## 2. Finalized Functional Requirements (`FR1` – `FR54`)

### 2.1 Access & Security (`FR1` – `FR4`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR1** | The system shall provide secure login, logout, and email-based password reset via ASP.NET Identity. | **M** | `T2.1` (+ `T3.1` SMTP) | Unique email (`D-09`); hashed passwords & lockout (`NFR2`) |
| **FR2** | The system shall enforce role-based authorization across 5 roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) and allow `Admin` to configure per-assistant permissions. | **M** | `T2.1` | `D-03`, `BR-07`, `BR-14` |
| **FR3** | The system shall allow visitors to submit a public `RegistrationRequest` and allow `Admin` to approve (assigning role and sending setup email) or reject it. | **S** | `T2.1`, `T3.2` (public form) | `Pending → Approved \| Rejected` |
| **FR4** | The system shall allow `Admin` to activate or deactivate user accounts without deleting historical records. | **M** | `T2.1` | Deactivated users cannot sign in (`BR-13`) |

### 2.2 People Management (`FR5` – `FR8`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR5** | The system shall manage `Student` profiles (CRUD, paginated search/filter, photo upload, downloadable QR ID card). | **M** | `T2.2` | `QRCoder`; upload rules (`BR-15`) |
| **FR6** | The system shall manage `Parent` profiles and link each parent to one or more `Student` records via `ParentStudent`. | **M** | `T2.2` | Unique `(ParentId, StudentId)` pair; `BR-04` |
| **FR7** | The system shall manage `Teacher` and `Assistant` profiles. | **M** | `T2.2` | Unique email (`D-09`) |
| **FR8** | The system shall allow `Admin` to bulk-import `Student` records from an Excel (`.xlsx`) file with row validation. | **C** | `T2.2` | `ClosedXML`; `BR-15` |

### 2.3 Academic Structure & Scheduling (`FR9` – `FR15`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR9** | The system shall manage `Academic Term` records (name, academic year, start/end dates, current term flag). | **S** | `T2.2` | End date after start date |
| **FR10** | The system shall manage `Course` and `Group` entities with assigned `Teacher`, level, and student `Capacity`. | **M** | `T2.2` | `BR-01` |
| **FR11** | The system shall manage physical `Room` records and detect schedule conflicts for `Teacher`, `Room`, and `Student` via `IConflictChecker`. | **S** | `T2.2` | `BR-02` |
| **FR12** | The system shall define weekly `Group Schedule` slots and automatically generate `Session` records for the term. | **M** | `T2.2` | `SessionStatus.Scheduled` |
| **FR13** | The system shall allow cancelling, rescheduling, or adding makeup `Session` records and notify affected students, parents, and teachers. | **S** | `T2.2` (+ `T3.1` delivery) | `BR-02`, `Part 4.9` |
| **FR14** | The system shall enroll students in groups, place excess requests on a `Waitlist Entry` queue when full, promote waitlisted students when seats open, and support group transfers. | **M** | `T2.2` | `BR-01`, `BR-02` |
| **FR15** | The system shall display a weekly `Session` calendar tailored to each role's scope. | **S** | `T2.2` | `BR-04` |

### 2.4 Attendance (`FR16` – `FR19`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR16** | The system shall record manual session `Attendance` (`Present`, `Absent`, `Late`, `Excused`) once per enrolled student per session. | **M** | `T2.3` | `BR-03`, `BR-16` on edit |
| **FR17** | The system shall support browser-camera QR check-in via a JSON endpoint that marks `Present` idempotently. | **S** | `T2.3` | `BR-03`, `BR-14` |
| **FR18** | The system shall display attendance history, calculated attendance rates, and absence reports per group and per student. | **M** | `T2.3` | `BR-04` |
| **FR19** | The system shall automatically notify linked `Parent`(s) when a student is marked `Absent`. | **M** | `T2.3` (+ `T3.1`) | `D-20`, `Part 4.9` |

### 2.5 Learning Content & Assignments (`FR20` – `FR22`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR20** | The system shall allow teachers to upload `Lecture` files or attach external video links (`Zoom`/`Meet`/`YouTube`/`Drive`) to a group. | **M** | `T2.3` | `D-13`, `BR-15` |
| **FR21** | The system shall restrict `Lecture` and `Assignment` access strictly to students enrolled in the owning `Group` (and the owning `Teacher`/`Admin`). | **M** | `T2.3` | `BR-04`, `BR-07`, `BR-15` |
| **FR22** | The system shall support `Assignment` creation with deadlines, student file/text `Submission` with `IsLate` flagging, and teacher grading with feedback. | **M** | `T2.3` | `D-18`, `BR-10`, `BR-15`, `BR-16` |

### 2.6 Assessment Engine (`FR23` – `FR28`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR23** | The system shall manage `Topic` tags per course and a reusable `Question Bank` supporting `MCQ`, `True/False`, and `Written` questions with `Difficulty`. | **M** | `T2.4` | — |
| **FR24** | The system shall allow teachers to build, publish, and close a `Quiz / Exam` from the bank with duration, question/option shuffling, `MaxAttempts`, and availability window. | **M** | `T2.4` | `BR-18`, `D-19` |
| **FR25** | The system shall allow enrolled students to take a timed online `Quiz Attempt` with AJAX autosave and server-enforced auto-submit at timeout. | **M** | `T2.4` | `BR-05`, `D-19`, `NFR4` |
| **FR26** | The system shall automatically grade objective questions (`MCQ`, `True/False`) and support manual teacher grading of `Written` answers. | **M** | `T2.4` | `BR-06`, `BR-10` |
| **FR27** | The system shall provide student answer/result review and teacher exam analytics (hardest questions, grade distribution). | **S** | `T2.4` | `BR-04` |
| **FR28** | The system shall maintain a unified `Gradebook` per `Group` and per `Student` combining assignments, quizzes, and manual grades. | **M** | `T2.4` | `BR-10`, `BR-16` |

### 2.7 Finance (`FR29` – `FR35`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR29** | The system shall manage `Subscription Plan` rules (`Monthly`, `PerTerm`, `PerSession`), `Subscription` records, and percentage/fixed discounts and scholarships. | **M** | `T2.5` | `BR-08`, `BR-09`, `D-11` |
| **FR30** | The system shall generate and track `Installment` schedules per `Subscription`. | **S** | `T2.5` | `Pending \| Paid \| PartiallyPaid \| Overdue` |
| **FR31** | The system shall record offline `Payment` entries (`Cash`, `Transfer`, `Wallet`), prevent overpayment, and generate PDF `Receipt` documents via `IPdfService`. | **M** | `T2.5` | `BR-08`, `BR-10`, `BR-16`, `NFR4` |
| **FR32** | The system shall track paid, remaining, and `Overdue` balances (evaluated on request) and trigger overdue payment reminders. | **M** | `T2.5` (+ `T3.1`) | `BR-08`, `BR-12` |
| **FR33** | The system shall support online payment through `IPaymentGateway` (Paymob sandbox + Mock adapter) with HMAC-verified, idempotent webhook confirmation. | **S** | `T3.1` | `D-07`, `BR-11`, `NFR4` |
| **FR34** | The system shall record center `Expense` entries and compute a simple profit-and-loss summary. | **C** | `T2.5` | `decimal(18,2)` |
| **FR35** | The system shall configure `TeacherPayRule` revenue-share rules and generate teacher payout reports. | **C** | `T2.5` | `Percentage \| FixedPerSession \| Monthly` |

### 2.8 Communication (`FR36` – `FR40`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR36** | The system shall deliver in-app `Notification` records via `INotificationService` with navbar unread count and mark-as-read support. | **M** | `T2.1` (base), `T3.1` | `Part 4.9`, `Part 13.2` |
| **FR37** | The system shall send SMTP email notifications (`MailKit`) via `IEmailSender` for key academic, access, and payment events. | **S** | `T3.1` | `Part 4.9`, `D-08` |
| **FR38** | The system shall support broadcasting `Announcement` messages to the entire `Center`, a `Group`, or a `Role`. | **S** | `T3.1` | Teachers scoped to own groups (`BR-04`) |
| **FR39** | The system shall generate one-click WhatsApp links (`wa.me`) with prefilled Arabic/English text for absences and overdue reminders. | **C** | `T3.1` | `D-08` (no official WhatsApp Business API) |
| **FR40** | The system shall allow students to submit an optional `StudentFeedback` survey (rating 1–5 + comment) for enrolled teachers/groups. | **C** | `T3.1` | `BR-04` |

### 2.9 Dashboards, Reports & Public Website (`FR41` – `FR43`, `FR54`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR41** | The system shall provide a dedicated, role-appropriate dashboard for `Admin`, `Teacher`, `Assistant`, `Student`, and `Parent`. | **M** | `T3.2` | `Part 4.1–4.5`, `Part 8` |
| **FR42** | The system shall provide a Reports Center exporting financial, attendance, and academic performance reports to PDF (`IPdfService`) and Excel (`ClosedXML`). | **S** | `T3.2` | — |
| **FR43** | The system shall generate a downloadable Student Progress Report PDF for `Parent` (for linked children only). | **S** | `T3.2` | `BR-04`, `BR-07` |
| **FR54** | The system shall provide a public website displaying center info, courses, teachers, public schedule, contact page, and registration request form. | **S** | `T3.2` | `[AllowAnonymous]`, zero PII exposure |

### 2.10 Artificial Intelligence (`FR44` – `FR48`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR44** | The system shall compute an explainable 0–100 `Risk Score` (`StudentRiskSnapshot`) with `RiskLevel` (`Low`/`Medium`/`High`) and reason strings via `IAiService`. | **M** | `T3.3` | Offline `Local` default (`D-05`, `Part 6.1`) |
| **FR45** | The system shall provide an extractive/AI lecture summarizer returning top sentences and key terms without sending student PII. | **S** | `T3.3` | `BR-17`, `NFR9` |
| **FR46** | The system shall generate draft `MCQ` and `True/False` questions from lecture text, requiring teacher review/editing before saving to the `Question Bank`. | **S** | `T3.3` | `IsAiGenerated = true`, `BR-17` |
| **FR47** | The system shall generate a personalized student `Study Plan` ordered from weakest to strongest `Topic`. | **C** | `T3.3` | `NFR9` |
| **FR48** | The system shall support switching `AI Mode` between `Local` (default, offline) and `Advanced` (LLM via API key) via configuration, showing a UI badge and falling back to `Local` on failure. | **C** | `T3.3` | `D-05`, `D-06`, `BR-17` |

### 2.11 System Administration & Localization (`FR49` – `FR53`)
| ID | Requirement Statement | Priority | Owning Task(s) | Key Rules / Notes |
|---|---|---|---|---|
| **FR49** | The system shall allow `Admin` to configure `Center` settings (name, logo, primary/secondary colors, contact info, currency label). | **M** | `T2.1` | `CenterId = 1`, `D-11` |
| **FR50** | The system shall maintain an `AuditLog` recording who changed grades, payments/refunds, or deletions, when (UTC), and old/new values. | **S** | `T2.1` | `BR-16`, `NFR8` |
| **FR51** | The system shall support soft delete (`IsDeleted`, `DeletedAt`) and restore for users and students while preserving history. | **C** | `T2.1` | `D-16`, `BR-13` |
| **FR52** | The system shall allow `Admin` to export a database backup package suitable for shared ASP.NET hosting. | **C** | `T3.2` | `Part 5.7`, `NFR5` |
| **FR53** | The system shall support Arabic (default, RTL) and English (LTR) switchable UI backed by `.ar.resx`/`.en.resx` resource files. | **S** | `T1.5` (kit), `T2.1` (wiring) | `D-12`, `NFR6` |

---

## 3. Non-Functional Requirements (`NFR1` – `NFR10`)

| ID | Category | Specification & Measurable Acceptance Criteria | Enforcement / Design Mechanism | Owning Task(s) | Verification (`T3.4`) |
|---|---|---|---|---|---|
| **NFR1** | **Performance** | Typical MVC pages load in **< 2 seconds** under ~100 concurrent users on the target shared host; all lists paginated (`default 10`, `max 50`), avoiding N+1 queries. | `AsNoTracking()` + DTO projections (`Part 13.2`), DB indexes on FKs & `Status`, pagination | All Phase 2/3 | Load/latency benchmark on host in `T3.4` *(not claimed before measuring)* |
| **NFR2** | **Security** | Passwords hashed via ASP.NET Identity; HTTPS enforced; `[ValidateAntiForgeryToken]` on every POST; upload extension/MIME/size validation + random filenames; login throttling/lockout; zero secrets in repo. | Identity lockout, Anti-Forgery, `BR-15`, `dotnet user-secrets` (`Part 10.5`) | `T2.1`, `T2.3`, `T3.4` | Automated & manual security test suite (`T3.4`) |
| **NFR3** | **Privacy** | Minors' data is strictly isolated: `Parent` views only `ParentStudent`-linked children; `Teacher` views only own `Group`s; `Student` views only enrolled group content; private uploads served via authorized endpoints. | `[Authorize(Roles = ...)]` + `IOwnershipService` (`BR-04`, `BR-07`, `D-14`) | `T2.1`–`T2.4`, `T3.1` | Cross-role/cross-record IDOR security tests (`T3.4`) |
| **NFR4** | **Reliability** | Financial payments, refunds, and quiz submissions execute within ACID DB transactions; no double-payment (`BR-08`, `BR-11`); optimistic concurrency (`RowVersion`) on `Payment`, `Grade`, `QuizAttempt`, `AssignmentSubmission`; double-submit idempotency. | Explicit BLL service transactions (`Part 13.2`), `RowVersion`, HMAC + `ProviderTransactionId` check | `T2.3`–`T2.5`, `T3.1` | Concurrency, webhook-replay, and quiz-timeout tests (`T3.4`) |
| **NFR5** | **Availability & Recoverability** | Hosted on standard ASP.NET shared hosting with SQL Server without always-on background workers (`D-10`); daily host DB backup plus `Admin` on-demand backup export (`FR52`); backup/restore procedure tested once (`Part 10.6`). | On-request overdue evaluation (`BR-12`), idempotent backup export | `T3.2`, `T3.5` | Backup & restore walkthrough verified once |
| **NFR6** | **Usability & Accessibility** | Consistent Bootstrap 5 UI supporting Arabic (`RTL`, default) and English (`LTR`) across desktop, tablet, and phone widths; zero hard-coded view strings; unified empty/error/loading states. | Shared UI kit (`T1.5`), `.ar.resx`/`.en.resx` (`T2.1`) | `T1.5`, `T2.1` | Responsive & RTL/LTR cross-browser check (Chrome, Edge) |
| **NFR7** | **Maintainability** | Strict 3-tier MVC layering (`Web → BLL → DAL`), DI, shared cross-task interfaces (`Part 5.4`), resource-backed enum statuses (`Part 7.3`), zero build warnings, and xUnit tests for every BLL service. | `Part 10` & `Part 13` rules, PR checklist | All Phase 2/3 | `dotnet build` (0 warnings) + `dotnet test` + code review |
| **NFR8** | **Auditability** | Every grade modification, payment/refund, and soft-delete/restore writes an immutable `AuditLog` entry (`UserId`, `Action`, `EntityName`, `EntityId`, `OldValue`, `NewValue`, UTC `Timestamp`, `IpAddress`). | `IAuditService` sharing caller `DbContext` transaction (`BR-16`, `Part 13.2`) | `T2.1`, `T2.3`–`T2.5` | Audit log verification tests in `T2.1`/`T3.4` |
| **NFR9** | **AI Safety & Offline Readiness** | `Local` AI mode operates 100% offline with zero API keys; `Advanced` mode never transmits student PII (names, phones, emails, parent info) and falls back to `Local` on failure; all calls logged in `AiRequestLog`. | `IAiService` provider factory/decorator (`BR-17`, `Part 5.6`, `Part 6`) | `T3.3` | Offline demo test + PII payload inspection test (`T3.4`) |
| **NFR10** | **Extensibility** | `CenterId = 1` retained cleanly on center-scoped entities (set centrally via base/save override) without multi-tenant query filters, enabling future SaaS expansion without schema rebuild. | `D-01`, `D-02`, `Part 7.5` | `T1.4`, `T2.1` | Schema review in `T1.4` & `T2.1` migration check |

---

## 4. Binding Business Rules Cross-Reference (`BR-01` – `BR-18`)

All requirements above enforce the server-side business rules defined in `SMART_CENTER_PROJECT_CONTEXT.md` Part 4.8:
- **Capacity & Scheduling:** `BR-01` (group capacity/waitlist), `BR-02` (teacher/room/student overlap prevention).
- **Attendance & Ownership:** `BR-03` (enrolled-only attendance upsert), `BR-04` (group/child data isolation), `BR-07` (every by-ID read/write checks authorization first).
- **Assessment Integrity:** `BR-05` (quiz window, `MaxAttempts`, server timer, idempotent submit), `BR-06` (objective auto-grade, written pending manual), `BR-18` (quiz locked once attempts exist).
- **Finance & Concurrency:** `BR-08` (`decimal(18,2)`, no overpayment, refund via compensating row), `BR-09` (non-negative `NetAmount`), `BR-10` (`RowVersion` optimistic concurrency), `BR-11` (HMAC + idempotent webhook), `BR-12` (on-request overdue evaluation).
- **Platform Governance & AI:** `BR-13` (deactivated/soft-deleted user rules), `BR-14` (assistant permissions), `BR-15` (upload validation & authorized private serving), `BR-16` (`AuditLog`), `BR-17` (zero PII to AI + `Local` fallback).
