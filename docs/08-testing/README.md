# Testing & Quality Assurance (`docs/08-testing/`)

> **Task:** `T3.4` — Testing and Quality Assurance  
> **Phase:** Phase 3 — Smart Layer, Portals, QA and Delivery  
> **Project:** Smart Educational Center Management Platform (`SmartCenter`)  
> **Coverage:** Unit tests for all BLL services, HTTP integration tests, security & isolation tests, traceable test cases (`FR1`–`FR54`, `NFR1`–`NFR10`, `BR-01`–`BR-18`), role-based UAT scripts, bug report log with fixes, and host performance verification.

---

## Deliverables Index

| Deliverable | File | Description |
|---|---|---|
| **1. Test Plan** | [test-plan.md](test-plan.md) | QA scope, test pyramid, environments (EF InMemory, SQLite `WebApplicationFactory`, Kestrel + SQL Server LocalDB), entry/exit criteria, and execution commands |
| **2. Traceable Test Cases** | [test-cases-and-traceability.md](test-cases-and-traceability.md) | Complete traceability mapping every Functional Requirement (`FR1`–`FR54`, highlighting all 27 **Must** requirements), Non-Functional Requirement (`NFR1`–`NFR10`), and Business Rule (`BR-01`–`BR-18`) to automated xUnit tests and manual UAT cases |
| **3. User Acceptance Scripts** | [uat-scripts.md](uat-scripts.md) | Step-by-step UAT verification scripts for all 5 authenticated roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) + anonymous `Visitor` + RTL/LTR cross-browser UI checks |
| **4. Bug Report Log** | [bug-report-log.md](bug-report-log.md) | 9 defects discovered during QA & security/integration testing (`BUG-001`–`BUG-009`) with root cause, owning task, fix location, and regression test references |
| **5. Host Performance Report** | [performance-report.md](performance-report.md) | Measured host latency benchmarks against `NFR1` (`< 2s` target) across key endpoints |
| **6. Automated Test Suite** | [SmartCenter.Tests](../../src/SmartCenter.Tests/) | xUnit test suite covering BLL unit tests (`FoundationTests`, `T2_2`–`T3_3`, `T3_4_RemainingBllUnitTests`), HTTP integration tests (`T3_4_IntegrationFlowTests`), security tests (`T3_4_SecurityTests`), and host performance (`T3_4_PerformanceTests`) |
