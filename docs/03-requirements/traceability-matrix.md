# Requirements Traceability Matrix (RTM)

> **Task:** T1.2 — Requirements Gathering  
> **Acceptance Rule:** Every Functional Requirement (`FR1`–`FR54`) maps to **at least one User Story** and **at least one Task Card**.  
> **Handoff To:** `T1.3` (Analysis Diagrams), `T1.4` (Architecture & Database Schema), `T3.4` (Test Plan & Test Cases).

---

## 1. Functional Requirements Traceability (`FR1` – `FR54`)

| FR ID | Requirement Summary | Priority | User Story ID(s) | Use Case ID(s) | Owning Task Card(s) | Verification Target (`T3.4`) |
|---|---|---|---|---|---|---|
| **FR1** | Login, logout, email password reset | M | `US-01`, `US-58` | `UC-01` | `T2.1` (+ `T3.1` SMTP) | Integration + Security test |
| **FR2** | 5-role auth & configurable assistant permissions | M | `US-02`, `US-36` | `UC-01` | `T2.1` | RBAC & permission unit/security tests |
| **FR3** | Public registration request & admin approval/reject | S | `US-03`, `US-56` | `UC-02` | `T2.1`, `T3.2` | Integration + UAT test |
| **FR4** | Activate / deactivate users | M | `US-04` | `UC-01` | `T2.1` | Unit + Security test (`BR-13`) |
| **FR5** | Manage students (CRUD, search, filter, photo, QR card) | M | `US-05`, `US-39`, `US-40` | `UC-06` | `T2.2` | Service unit + UAT test |
| **FR6** | Manage parents & link to one or more students | M | `US-07`, `US-49` | `UC-16` | `T2.2` | Unit + `ParentStudent` security test |
| **FR7** | Manage teachers and assistants | M | `US-08` | `UC-01` | `T2.2` | Service unit test |
| **FR8** | Import students from Excel | C | `US-06` | — *(Bulk Admin)* | `T2.2` | Unit / manual import test |
| **FR9** | Academic years and terms | S | `US-09` | `UC-03` | `T2.2` | Service unit test |
| **FR10** | Courses and groups (capacity, teacher, level) | M | `US-10` | `UC-03` | `T2.2` | Service unit test |
| **FR11** | Rooms & teacher/room/student conflict detection | S | `US-10`, `US-11` | `UC-03`, `UC-04` | `T2.2` | `IConflictChecker` unit tests (`BR-02`) |
| **FR12** | Weekly group schedule with auto-generated sessions | M | `US-11` | `UC-03` | `T2.2` | Session generation unit test |
| **FR13** | Cancel/reschedule/makeup session + notifications | S | `US-12` | `UC-03` *(variant)* | `T2.2` (+ `T3.1`) | Unit + notification integration test |
| **FR14** | Enroll student, waitlist when full, transfer groups | M | `US-13` | `UC-04` | `T2.2` | Capacity & waitlist unit tests (`BR-01`) |
| **FR15** | Weekly calendar per role | S | `US-23`, `US-36`, `US-40` | — *(View/Query)* | `T2.2` | Role-scoped query test (`BR-04`) |
| **FR16** | Manual attendance (`Present`/`Absent`/`Late`/`Excused`) | M | `US-24`, `US-37` | `UC-05`, `UC-06` | `T2.3` | Upsert unit test (`BR-03`) |
| **FR17** | QR check-in | S | `US-37` | `UC-06` | `T2.3` | Idempotent check-in endpoint test |
| **FR18** | Attendance history, rates, and absence report | M | `US-25`, `US-44`, `US-50` | `UC-16` | `T2.3` | Rate calculation unit test |
| **FR19** | Automatic parent notification on absence | M | `US-24`, `US-37`, `US-51` | `UC-05` | `T2.3` (+ `T3.1`) | Integration test (`D-20`) |
| **FR20** | Teacher uploads lectures (file or video link) | M | `US-26`, `US-41` | `UC-07` | `T2.3` | Upload validation test (`BR-15`) |
| **FR21** | Students see only enrolled groups' content | M | `US-23`, `US-41` | `UC-07` | `T2.3` | Ownership security test (`BR-04`) |
| **FR22** | Assignments: deadline, submission, grading, late flag | M | `US-27`, `US-42` | `UC-08`, `UC-09` | `T2.3` | Submission + grading + `IsLate` tests |
| **FR23** | Question bank with topics and difficulty | M | `US-28`, `US-29` | `UC-10`, `UC-18` | `T2.4` | Bank CRUD unit test |
| **FR24** | Build quiz/exam (timer, shuffle, attempts, window) | M | `US-30` | `UC-10` | `T2.4` | Draft lock & publish tests (`BR-18`) |
| **FR25** | Student takes timed quiz with autosave & auto-submit | M | `US-43` | `UC-11` | `T2.4` | Timer, reload, double-submit tests (`BR-05`) |
| **FR26** | Auto-grade objective; manual grade written | M | `US-31`, `US-43` | `UC-11`, `UC-12` | `T2.4` | Grading & concurrency tests (`BR-06`, `BR-10`) |
| **FR27** | Result/answer review & exam analytics | S | `US-32`, `US-44`, `US-50` | `UC-12` | `T2.4` | Analytics & review authorization test |
| **FR28** | Gradebook per group and per student | M | `US-33`, `US-44`, `US-50` | `UC-12`, `UC-16` | `T2.4` | Aggregation & concurrency test |
| **FR29** | Subscription plans, discounts, and scholarships | M | `US-14`, `US-15` | `UC-13` | `T2.5` | Discount/net math unit tests (`BR-09`) |
| **FR30** | Installment schedules | S | `US-15` | `UC-13`, `UC-15` | `T2.5` | Installment split & status tests |
| **FR31** | Record offline payments & print PDF receipt | M | `US-38`, `US-53` | `UC-13`, `UC-14` | `T2.5` | Balance, overpayment & PDF tests (`BR-08`) |
| **FR32** | Paid, remaining, overdue amounts & reminders | M | `US-15`, `US-38`, `US-39`, `US-46`, `US-51`, `US-52` | `UC-13`, `UC-15` | `T2.5` (+ `T3.1`) | On-request overdue test (`BR-12`) |
| **FR33** | Online payment via gateway (sandbox/mock) | S | `US-46`, `US-52`, `US-53` | `UC-14` | `T3.1` | Webhook HMAC & replay tests (`BR-11`) |
| **FR34** | Center expenses & simple profit/loss summary | C | `US-16` | — *(Finance Admin)* | `T2.5` | P&L calculation unit test |
| **FR35** | Teacher revenue-share rules & payout report | C | `US-17` | — *(Finance Admin)* | `T2.5` | Payout calculation unit test |
| **FR36** | In-app notifications | M | `US-12`, `US-18`, `US-35`, `US-38`, `US-47`, `US-51` | `UC-05`, `UC-07`, `UC-09`, `UC-10`, `UC-12`, `UC-13`, `UC-14`, `UC-15`, `UC-17`, `UC-19` | `T2.1` (base), `T3.1` | Notification creation & read-state tests |
| **FR37** | Email notifications for key events | S | `US-03`, `US-12`, `US-18`, `US-47`, `US-51` | `UC-02`, `UC-05`, `UC-14`, `UC-15`, `UC-19` | `T3.1` | `IEmailSender` mock/integration test |
| **FR38** | Announcements to center, group, or role | S | `US-18`, `US-35` | `UC-19` | `T3.1` | Audience scoping & auth test |
| **FR39** | One-click WhatsApp link with prefilled text | C | `US-39` | `UC-15` | `T3.1` | URL formatting & UI test (`D-08`) |
| **FR40** | Student feedback survey | C | `US-48` | — *(Student Survey)* | `T3.1` | Enrollment check & rating bounds test |
| **FR41** | Dashboard per role (5 roles) | M | `US-19`, `US-34`, `US-36`, `US-40`, `US-49` | `UC-01`, `UC-16` | `T3.2` | Role landing & KPI accuracy tests |
| **FR42** | Export reports to PDF/Excel | S | `US-19`, `US-54` | `UC-16` | `T3.2` | Export file generation smoke test |
| **FR43** | Student progress report PDF for parents | S | `US-54` | `UC-16` | `T3.2` | Ownership + PDF generation test |
| **FR44** | Explainable Student Risk Score | M | `US-19`, `US-34` | `UC-17` | `T3.3` | Risk score formula & reasons unit tests |
| **FR45** | Lecture summarizer | S | `US-26` | — *(Lecture AI)* | `T3.3` | Local extractive summary unit test |
| **FR46** | Question generator with teacher review | S | `US-29` | `UC-18` | `T3.3` | Draft generation & no-auto-save test |
| **FR47** | Personalized study plan from weak topics | C | `US-45` | — *(Student AI)* | `T3.3` | Weak-topic ordering unit test |
| **FR48** | AI mode switch (`Local` / `Advanced`) by config | C | `US-19`, `US-20` | `UC-17`, `UC-18` | `T3.3` | Fallback & zero-PII tests (`BR-17`) |
| **FR49** | Center settings (name, logo, colors, contact, currency) | M | `US-20` | — *(Admin Settings)* | `T2.1` | Settings persistence & layout test |
| **FR50** | Audit log for grades, payments, deletions | S | `US-21` | `UC-09`, `UC-12`, `UC-13`, `UC-20` | `T2.1` | `IAuditService` verification test (`BR-16`) |
| **FR51** | Soft delete and restore | C | `US-22` | — *(Admin Archive)* | `T2.1` | Soft-delete query & restore test (`D-16`) |
| **FR52** | Database backup export | C | `US-22` | `UC-20` | `T3.2` | Admin-only export & audit test |
| **FR53** | Arabic/English with RTL | S | `US-57` | — *(Cross-cutting)* | `T1.5` (kit), `T2.1` (wiring) | RTL/LTR & localization UAT check |
| **FR54** | Public website (courses, teachers, schedule, contact, registration) | S | `US-55`, `US-56` | `UC-02` | `T3.2` | Anonymous browsing & form test |

---

## 2. Non-Functional Requirements Traceability (`NFR1` – `NFR10`)

| NFR ID | Attribute | Related FRs / UCs | User Stories | Owning Task(s) | Verification Approach (`T3.4`) |
|---|---|---|---|---|---|
| **NFR1** | Performance (<2s @ ~100 users) | `FR5`, `FR15`, `FR25`, `FR41` | `US-05`, `US-19`, `US-43` | All Phase 2/3 | Host response-time measurement in `T3.4` |
| **NFR2** | Security (auth, HTTPS, CSRF, uploads, secrets) | `FR1`–`FR4`, `FR20`, `FR22`, `FR52` | `US-01`, `US-02`, `US-04`, `US-58` | `T2.1`, `T2.3`, `T3.4` | Security test suite (CSRF, lockout, upload checks) |
| **NFR3** | Privacy (minors, parent→child, teacher→group) | `FR6`, `FR18`, `FR21`, `FR43`, `FR44` | `US-23`, `US-41`, `US-49`, `US-50` | `T2.1`–`T2.4`, `T3.1` | Cross-tenant/IDOR authorization tests |
| **NFR4** | Reliability (transactions, `RowVersion`, idempotency) | `FR22`, `FR25`, `FR26`, `FR28`, `FR31`, `FR33` | `US-27`, `US-31`, `US-38`, `US-43`, `US-46`, `US-52` | `T2.3`–`T2.5`, `T3.1` | Concurrency, double-submit & webhook replay tests |
| **NFR5** | Availability & Backup (shared host, no daemon) | `FR32`, `FR52` | `US-22` | `T3.2`, `T3.5` | Host compatibility & backup/restore verification |
| **NFR6** | Usability (Arabic RTL / English LTR, responsive) | `FR5`, `FR53` | `US-05`, `US-57` | `T1.5`, `T2.1` | Chrome & Edge RTL/LTR responsive UAT |
| **NFR7** | Maintainability (3-tier DI, enums, unit tests) | All (`FR1`–`FR54`) | All | All Phase 2/3 | `dotnet build` (0 warnings) + `dotnet test` |
| **NFR8** | Auditability (`AuditLog` on grades/payments/deletes) | `FR22`, `FR26`, `FR28`, `FR31`, `FR50`, `FR51` | `US-21`, `US-27`, `US-31`, `US-33` | `T2.1`, `T2.3`–`T2.5` | Audit row assertion tests |
| **NFR9** | AI Safety (offline `Local`, zero PII to LLM) | `FR44`–`FR48` | `US-26`, `US-29`, `US-45` | `T3.3` | Offline mode test + PII sanitization test |
| **NFR10** | Extensibility (`CenterId = 1` retained) | `FR49` | `US-20` | `T1.4`, `T2.1` | ERD/migration inspection |

---

## 3. Downstream Task Card Coverage Matrix

| Task Card | Phase | Assigned Functional Requirements | Total FRs |
|---|---|---|---|
| **T1.5** | Phase 1 | `FR53` *(UI kit RTL/LTR foundation)* | 1 *(shared)* |
| **T2.1** | Phase 2 | `FR1`, `FR2`, `FR3` *(approval)*, `FR4`, `FR36` *(base)*, `FR49`, `FR50`, `FR51`, `FR53` *(wiring)* | 9 |
| **T2.2** | Phase 2 | `FR5`, `FR6`, `FR7`, `FR8`, `FR9`, `FR10`, `FR11`, `FR12`, `FR13` *(session ops)*, `FR14`, `FR15` | 11 |
| **T2.3** | Phase 2 | `FR16`, `FR17`, `FR18`, `FR19` *(trigger)*, `FR20`, `FR21`, `FR22` | 7 |
| **T2.4** | Phase 2 | `FR23`, `FR24`, `FR25`, `FR26`, `FR27`, `FR28` | 6 |
| **T2.5** | Phase 2 | `FR29`, `FR30`, `FR31`, `FR32` *(balances/trigger)*, `FR34`, `FR35` | 6 |
| **T3.1** | Phase 3 | `FR13` *(delivery)*, `FR19` *(delivery)*, `FR32` *(delivery)*, `FR33`, `FR36` *(full)*, `FR37`, `FR38`, `FR39`, `FR40` | 9 *(6 primary + 3 delivery)* |
| **T3.2** | Phase 3 | `FR3` *(public form)*, `FR41`, `FR42`, `FR43`, `FR52`, `FR54` | 6 *(5 primary + 1 form)* |
| **T3.3** | Phase 3 | `FR44`, `FR45`, `FR46`, `FR47`, `FR48` | 5 |

---

## 4. T1.2 Acceptance Checklist

- [x] Stakeholder analysis completed for Owner/`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`, `Visitor`, and system actors (interest, influence, needs, constraints).
- [x] **58 User Stories** (`US-01`–`US-58`) written by role in `"As a <role>, I want … so that …"` format with testable acceptance criteria.
- [x] **20 Use Cases** (`UC-01`–`UC-20`) written in structured textual form (actors, preconditions, main flow, alternate flows, postconditions).
- [x] All **54 Functional Requirements** (`FR1`–`FR54`, MoSCoW) and **10 Non-Functional Requirements** (`NFR1`–`NFR10`) finalized consistently with `SMART_CENTER_PROJECT_CONTEXT.md` Part 9.
- [x] Full traceability matrix links every `FR1`–`FR54` to at least one user story and at least one task card.
- [x] Ready for handoff to **`T1.3`** (Analysis), **`T1.4`** (Architecture & DB Design), and **`T3.4`** (QA & Testing).
