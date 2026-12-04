# Key Performance Indicators (KPIs)

> **Task:** T1.1 — Planning, Literature Review and Repository  
> **Verification Policy (Part 10.6 & NFR1):** Targets are engineering and evaluation goals. Actual measurements are collected and reported **only after** testing on the deployed/local system in **T3.4**—never claimed beforehand.

---

## 1. Core Project KPIs

| # | KPI | Definition / Formula | Target | Measurement Method & Evidence | Verification Task |
|---|---|---|---|---|---|
| **KPI-1** | **Page Response Time** | Server + page load latency for typical list, dashboard, and detail pages under simulated load (~100 concurrent users on the shared host, NFR1). | **< 2.0 seconds** (typical pages) | Measured on the target ASP.NET shared host (and local baseline benchmark) using browser DevTools / load-test script in `T3.4`; recorded in `docs/08-testing/`. | **T3.4** |
| **KPI-2** | **Host Uptime** | Percentage of successful HTTP health/home-page checks during the evaluation & demo window on the shared ASP.NET host, backed by tested backup/restore readiness (NFR5). | **≥ 99% during demo/evaluation window** + **1 verified backup export/restore drill** | Periodic HTTP availability checks during UAT/demo window + documented Admin backup export and DB restore verification on SQL Server. | **T3.2 / T3.4 / T3.5** |
| **KPI-3** | **Attendance Sessions Recorded** | Percentage of scheduled demo `Session`s with complete `Attendance` capture (manual or QR check-in) and **0 duplicate `(StudentId, SessionId)` records** (BR-03, FR16–FR18), plus parent alert creation on `Absent` (D-20). | **100% of scheduled demo sessions recorded** with **0 duplicate rows** | Verified against seeded multi-group term data + UAT test runs (manual marking + browser QR scan) and automated service tests for BR-03 upsert behavior. | **T2.3 / T3.4** |
| **KPI-4** | **Quiz Auto-Grading Accuracy** | Percentage of objective questions (`MCQ`, `True/False`) automatically scored identically to the defined answer key, including edge cases (timeout auto-submit, reload, double-submit idempotency — BR-05, BR-06, FR26). | **100% deterministic accuracy** | Automated xUnit unit and integration tests covering `QuizAttempt` scoring, server timer enforcement, `AutoSubmitted` timeout path, and concurrency (`RowVersion`). | **T2.4 / T3.4** |
| **KPI-5** | **User Adoption (Academic Demo / UAT)** | Completion rate of end-to-end role workflows across all 5 roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) during UAT, plus public registration completion and `StudentFeedback` survey scores (FR40). | **5/5 role UAT scripts passed**; **100% core task completion** by test evaluators without critical UX blockers | Documented UAT checklist execution (`T3.4`) across all 5 roles, registration request flow validation, and demo survey ratings collected in `docs/08-testing/`. | **T3.1 / T3.4 / T3.5** |

---

## 2. Supporting Engineering Quality Gates

In addition to the 5 primary KPIs above, every Pull Request and Phase Gate tracks:
- **Build & Test Health:** `0` compiler warnings, `100%` passing automated unit/integration/security tests, clean `dotnet format`.
- **Requirement Traceability:** `100%` of **Must (M)** functional requirements (`FR1`–`FR54` Must subset) mapped to passing automated or documented manual tests (`T3.4`).
- **AI Privacy & Offline Resilience:** `0` student PII fields transmitted externally (`AiRequestLog` audit) and `100%` availability of `Local` Risk Score, summarizer, and question generator with no API key (`T3.3`).
