# Architecture and Database Design (`docs/05-design/`)

> **Task:** `T1.4` — Architecture and Database Design  
> **Phase:** Phase 1 — Plan and Design  
> **Track:** DEPI (Digital Egypt Pioneers Initiative) — Full Stack .NET  
> **Authoritative Source:** [SMART_CENTER_PROJECT_CONTEXT.md](../../SMART_CENTER_PROJECT_CONTEXT.md) (Parts 2, 3.2, 4, 5, 6, 7, 8, 9, 10, 12, 13)  
> **Upstream Inputs:** `docs/01-planning/*` (`T1.1`), `docs/03-requirements/*` (`T1.2`), `docs/04-analysis/*` (`T1.3`)  
> **Handoff To:** **`T2.1`** *(blocking input for Schema v1 migration and shared service interfaces)*, `T3.5` *(final technical documentation)*

---

## 1. Purpose

This directory defines the complete **software architecture, component and deployment topology, technology stack rationale, class and entity-relationship models, logical/physical SQL Server schema, security design, and AI layer design** for the **Smart Educational Center Management Platform** (`CenterId = 1`).

The design is engineered directly for **`T2.1` (Foundation, Security and Shared Services)** so `T2.1` can implement all DAL entities, enums, `DbContext` configurations, and the single Phase-2 EF Core migration alongside the 9 shared BLL interface contracts (`Part 5.4`) without inventing requirements or breaking the existing single-center baseline.

> **Baseline Verification Note (`Part 5.1` & `Part 7.1`):** As of `T1.4`, the `src/` directory is `[Pending baseline import]` (per `README.md`). Per `Part 5.1`, *"before changing anything, read the existing class/table names in the repo. Existing names are final and must not be renamed. If this file's names differ from the code for an existing entity, the code wins."* `T2.1` must verify the exact baseline class/table/project names in `src/` upon import before generating the migration.

---

## 2. Deliverables Index

| Deliverable | Document | Linked Diagrams (`diagrams/`) | Primary Scope |
|---|---|---|---|
| **1. Software Architecture & Shared Contracts** | [architecture.md](architecture.md) | `comp-01-architecture`, `dep-01-shared-hosting` | 3-tier MVC (`Web → BLL → DAL`), DI, `ServiceResult`, transactions, `Part 5.4` interfaces, shared-hosting constraints (`Part 5.7`), Component & Deployment diagrams |
| **2. Tech Stack & License Rationale** | [tech-stack.md](tech-stack.md) | — | Approved stack (`Part 5.2`), architectural rationale, and verified license terms (`QuestPDF` Community, `ClosedXML`, `QRCoder`, `MailKit`, etc.) |
| **3. Class Diagrams** | [class-diagram.md](class-diagram.md) | `cls-01-bll-contracts`, `cls-02-domain-entities` | BLL service contracts/implementations, domain entities, DAL enums, and controller/service boundaries |
| **4. Entity-Relationship Diagrams (ERD)** | [erd.md](erd.md) | `erd-01-people-academic`, `erd-02-assessment-finance-ai` | Complete ERD covering baseline (`Part 7.1`) + Appendix C (`Part 7.2`) entities and `Part 7.4` relationships |
| **5. Logical & Physical Database Schema** | [database-schema.md](database-schema.md) | — | Tables, columns, SQL Server types, PKs/FKs (`DeleteBehavior.Restrict`), unique & query indexes, `Part 7.3` enums (zero free strings), `RowVersion`, normalization, `CenterId = 1` (`Part 7.5`), and `DbSeeder` blueprint |
| **6. Security Design** | [security-design.md](security-design.md) | `sec-01-auth-ownership` | ASP.NET Identity cookie auth, 5-role RBAC + `Assistant` flags (`BR-14`), `IOwnershipService` (`BR-04`/`BR-07`), CSRF/PRG, upload & private file serving (`BR-15`), Paymob HMAC (`BR-11`), `AuditLog` (`BR-16`), `dotnet user-secrets` |
| **7. AI Layer Design** | [ai-design.md](ai-design.md) | `ai-01-provider-fallback` | `IAiService` (`Part 5.6`), `Local` vs `Advanced` providers, zero-PII boundary (`BR-17`), `AiRequestLog`, `StudentRiskSnapshot` (`30/30/20/20` formula), summarizer, MCQ/T-F generator, study plan (`Part 6`) |

---

## 3. Binding Architectural Invariants

Every downstream task (`T2.1`–`T3.5`) must preserve these non-negotiable constraints from `SMART_CENTER_PROJECT_CONTEXT.md`:

1. **Single-Center Architecture (`D-01`, `D-02`, `Part 7.5`, `NFR10`):** `CenterId` stays fixed to `1` on center-scoped tables, assigned centrally in one place (`BaseEntity` / `DbContext.SaveChangesAsync` override). **No** multi-tenant query filters, **no** tenant middleware, **no** Platform Super Admin.
2. **Strict 3-Tier Dependency Direction (`Part 13.1`):** `Views` → `ViewModels/DTOs/Helpers/Constants`; `Controllers` → `BLL Service Interfaces/ViewModels/DTOs/Constants`; `Services (BLL)` → `DAL (DbContext/Entities/Enums)/Service Interfaces/DTOs/ICurrentUserService`; `Entities/Enums` → nothing.
3. **Cross-Task Isolation (`Part 5.4`, `Part 11.2`):** Cross-module calls go strictly through the 9 shared BLL interfaces (`ICurrentUserService`, `INotificationService`, `IAuditService`, `IPdfService`, `IPaymentGateway`, `IAiService`, `IEmailSender`, `IConflictChecker`, `IOwnershipService`).
4. **Enum-Only Statuses (`Part 0 #5`, `Part 7.3`, `Part 13.1`):** All statuses and types use DAL `Enums` with resource-backed display names (`.ar.resx` / `.en.resx`); zero free-text status strings.
5. **Single-Commit Transactions (`Part 13.2`):** `INotificationService` and `IAuditService` enqueue changes on the shared scoped `DbContext` and **never** call `SaveChangesAsync()`; the calling BLL use-case service commits once.
6. **Concurrency, Money & Time (`BR-08`, `BR-10`, `D-17`, `Part 13.2`):** Money is `decimal(18,2)`; timestamps are stored in **UTC** and rendered in **Cairo time**; optimistic concurrency uses `RowVersion` (`Payment`, `Grade`, `QuizAttempt`, `AssignmentSubmission`, plus `Subscription` as noted in `database-schema.md`).
7. **Shared-Host Readiness (`Part 5.7`, `BR-12`, `D-10`):** No Docker, no CI server, no always-on background worker. Overdue evaluation runs idempotently **on request**. All lists paginate (`PagedResult<T>`, default `10`, max `50`) using `AsNoTracking()` + `Select` DTO projections.
8. **Zero-PII Offline-First AI (`D-05`, `D-06`, `BR-17`, `NFR9`):** `Local` mode is default and requires no API key or internet. External LLM calls (`Advanced` mode) receive zero student PII and fall back gracefully to `Local`.

---

## 4. Blocking Handoff Checklist for `T2.1`

Before `T2.1` runs `dotnet ef migrations add` and merges Schema v1 into `develop`:

- [ ] Inspect imported `src/` solution to confirm exact `<Solution>.sln` and `<Project>.DAL / .BLL / .Web / .Tests` names (`Part 5.5`).
- [ ] Verify exact existing baseline class and table names (`Part 7.1`: `Center`, `ApplicationUser`, `Student`, `Teacher`, `Assistant`, `Course`, `Group`, `Session`, `Attendance`, `SubscriptionPlan`/`Subscription`, `Payment`, `Lecture`, `Assignment`, `Grade`, `Quiz`) and keep them unchanged (`D-15`).
- [ ] Implement all 22 enums in `<Project>.DAL/Enums/` (`database-schema.md` §5).
- [ ] Add all new entities (`Part 7.2`) and baseline column extensions (`Part 7.1`) with `DeleteBehavior.Restrict` and required indexes (`Part 7.4`).
- [ ] Register all shared BLL interfaces (`Part 5.4`) in `Program.cs` with scoped/transient lifetimes (`architecture.md` §3).
- [ ] Configure ASP.NET Identity (`Parent` role added), `CenterId = 1` save override (`Part 7.5`), localization (`.ar.resx`/`.en.resx`), and `DbSeeder` (`Part 10.4`).
