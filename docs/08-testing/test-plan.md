# QA Test Plan — Smart Educational Center Management Platform

> **Task:** `T3.4` — Testing and Quality Assurance  
> **System Under Test:** `SmartCenter.DAL`, `SmartCenter.BLL`, `SmartCenter.Web` (.NET 10 ASP.NET Core MVC)  
> **Reference Baseline:** `docs/03-requirements/requirements-specification.md`, `docs/03-requirements/traceability-matrix.md`

---

## 1. Objectives & Scope

The QA strategy validates that all **54 Functional Requirements (`FR1`–`FR54`)**—especially all **27 Must (`M`)** requirements—**10 Non-Functional Requirements (`NFR1`–`NFR10`)**, and **18 Business Rules (`BR-01`–`BR-18`)** work reliably and securely before the Phase 3 Gate.

### In-Scope Testing Layers
1. **BLL Unit & Component Tests:** Direct service-layer verification across all BLL services in `SmartCenter.BLL` using EF Core InMemory databases, mocked external adapters (`IEmailSender`, `IHttpClientFactory`, `ICurrentUserService`), and deterministic clocks.
2. **End-to-End HTTP Integration Tests:** Full ASP.NET Core MVC request/response pipeline via `WebApplicationFactory<Program>` (`SmartCenterWebAppFactory`) backed by an in-memory relational SQLite database seeded with `DbSeeder.SeedAsync`, exercising real Razor views, cookie authentication, anti-forgery tokens, PDF/ZIP generation, and redirects.
3. **Security & Isolation Tests:** Automated HTTP and helper-level verification of:
   - Unauthenticated redirect to `/Account/Login` and RBAC enforcement across all 5 roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`)
   - Strict `ParentStudent` child isolation across portal, student profile, QR card, receipt PDF, progress PDF, and `POST /Parent/PayDue`
   - Teacher cross-group and Student enrollment/submission IDOR isolation
   - Deactivated user login rejection (`BR-13`) and Identity lockout after 5 failed attempts (`NFR2`)
   - Upload validation (`.exe`, `.svg`, spoofed MIME, oversize, null MIME, path traversal) (`BR-15`)
   - Anti-forgery enforcement (`400 BadRequest` on missing form/header tokens) and Paymob webhook HMAC rejection (`401 Unauthorized`) (`BR-11`)
4. **User Acceptance Testing (UAT):** Role-based manual verification scripts (`uat-scripts.md`) covering workflows requiring visual/browser confirmation (RTL/LTR layout switching, responsive viewports, browser-camera QR check-in, PDF layout inspection).
5. **Host Performance Check:** Concurrent endpoint benchmarking against the `< 2000 ms` `NFR1` latency budget.

### Out of Scope
- External live Paymob production charges (tested via `MockPaymentGateway` and Paymob HMAC verification).
- Live external SMTP server delivery or external Gemini LLM API calls (tested via `RecordingEmailSender`, `MailKitEmailSender` fallback, and `LocalAiProvider` + failure-fallback tests).

---

## 2. Test Environments & Tooling

| Layer | Host / Provider | Purpose |
|---|---|---|
| **Unit Tests** | xUnit 2.x + Moq + EF Core InMemory | Fast isolated BLL validation (`FoundationTests`, `T2_2`–`T3_3`, `T3_4_RemainingBllUnitTests`) |
| **HTTP Integration & Security** | `WebApplicationFactory<Program>` + SQLite (`:memory:`) | Full MVC + Razor + Identity + Cookie + Anti-Forgery + Relational EF Core SQL translation |
| **Host Performance** | `WebApplicationFactory<Program>` (file-backed SQLite) + live Kestrel (`MSSQLLocalDB`) | Concurrent request latency measurement under `NFR1` |

### Execution Commands
```powershell
dotnet restore src/SmartCenter.sln
dotnet build src/SmartCenter.sln --no-restore
dotnet test src/SmartCenter.sln --no-restore
```

---

## 3. Test Suite Inventory

| Test File | Scope |
|---|---|
| [FoundationTests.cs](../../src/SmartCenter.Tests/FoundationTests.cs) | `CenterId=1` convention, `OwnershipService`, `AuditService`, `NotificationService`, `AiServiceStub`, `CenterSettingsService` |
| [T2_2_PeopleAndAcademicTests.cs](../../src/SmartCenter.Tests/T2_2_PeopleAndAcademicTests.cs) | Capacity/waitlist (`BR-01`), conflict detection (`BR-02`), role scoping (`BR-04`), session cancel/reschedule/makeup, student QR & Excel import, assistant permissions (`BR-14`) |
| [T2_3_AttendanceContentAssignmentTests.cs](../../src/SmartCenter.Tests/T2_3_AttendanceContentAssignmentTests.cs) | QR check-in (`BR-03`), absent parent alert (`D-20`), lecture visibility, assignment submission/grading (`BR-10`, `BR-16`), upload validation (`BR-15`) |
| [T2_4_AssessmentEngineTests.cs](../../src/SmartCenter.Tests/T2_4_AssessmentEngineTests.cs) | Question bank, quiz publish lock (`BR-18`), timed quiz autosave/auto-submit (`BR-05`), objective/written grading (`BR-06`), analytics, gradebook (`BR-10`, `BR-16`) |
| [T2_5_FinanceCoreTests.cs](../../src/SmartCenter.Tests/T2_5_FinanceCoreTests.cs) | Plans & discounts (`BR-09`), installments, payments/refunds/overpayment/`RowVersion` (`BR-08`, `BR-10`), overdue (`BR-12`), PDF receipt, expenses/P&L, teacher payouts |
| [T3_1_NotificationsParentPaymentTests.cs](../../src/SmartCenter.Tests/T3_1_NotificationsParentPaymentTests.cs) | WhatsApp links (`wa.me`), announcements, feedback survey, parent portal isolation, online payment HMAC & replay idempotency (`BR-11`) |
| [T3_2_DashboardsReportsPublicTests.cs](../../src/SmartCenter.Tests/T3_2_DashboardsReportsPublicTests.cs) | 5 role dashboards, PDF/Excel reports, parent progress PDF (`BR-07`), public catalog with zero PII, admin backup ZIP |
| [T3_3_AiModuleTests.cs](../../src/SmartCenter.Tests/T3_3_AiModuleTests.cs) | Explainable Risk Score, offline summarizer, question generator, study plan, `Advanced` → `Local` fallback & zero PII (`BR-17`), AI Insights scoping |
| [T3_4_RemainingBllUnitTests.cs](../../src/SmartCenter.Tests/T3_4_RemainingBllUnitTests.cs) | `UserManagementService`, `RegistrationRequestService`, `AuditLogQueryService`, `ProfileService`, `NotificationService` inbox/email, `ParentService`, `TeacherService`, `AssistantService`, `AcademicTermService`, `CourseService`, `RoomService`, `PaymentGateways`, `CairoTimeConverter`, `PagedResult` |
| [T3_4_IntegrationFlowTests.cs](../../src/SmartCenter.Tests/T3_4_IntegrationFlowTests.cs) | End-to-end MVC HTTP flows: public browsing + registration approval, 5-role login/dashboard/logout, attendance → parent notification, timed quiz flow, parent online mock payment + webhook idempotency + progress PDF, AI tools + backup ZIP + culture switch |
| [T3_4_SecurityTests.cs](../../src/SmartCenter.Tests/T3_4_SecurityTests.cs) | RBAC matrix, `ParentStudent` IDOR prevention, teacher/student group isolation, deactivated account + lockout, dangerous upload blocking, anti-forgery + HMAC `401` |
| [T3_4_PerformanceTests.cs](../../src/SmartCenter.Tests/T3_4_PerformanceTests.cs) | Concurrent host latency verification against `NFR1` (`< 2000 ms`) |

---

## 4. Entry & Exit Criteria

- **Entry Criteria:** Phase 2 (`T2.1`–`T2.5`) and Phase 3 (`T3.1`–`T3.3`) feature branches merged into `main`; solution compiles cleanly.
- **Exit Criteria:**
  1. `dotnet test src/SmartCenter.sln` passes with **0 failures** and **0 skipped tests**.
  2. Every **Must (`M`)** requirement (`27/27`) has at least one passing automated test or documented UAT case.
  3. All security tests (RBAC, `ParentStudent` isolation, upload validation, anti-forgery, HMAC) pass.
  4. All P1/P2 defects discovered during QA are fixed and verified with regression tests in [bug-report-log.md](bug-report-log.md).
  5. Host latency benchmark meets `NFR1` (`< 2000 ms`).
