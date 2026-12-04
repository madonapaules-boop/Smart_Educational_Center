# Contributing Guidelines — Smart Educational Center Management Platform

Welcome to the **Smart Educational Center** repository. Because **5 developers** work in parallel across **3 phases**, every contributor (and AI assistant) must follow these conventions strictly so all modules integrate cleanly.

> **Single Source of Truth:** Always consult [SMART_CENTER_PROJECT_CONTEXT.md](SMART_CENTER_PROJECT_CONTEXT.md) before starting a task.

---

## 1. Repository Structure

```text
SmartCenter/
├─ .github/                    # Issue & PR templates (T1.1)
├─ docs/
│  ├─ 01-planning/             # T1.1
│  ├─ 02-literature-review.md  # T1.1 (+ T3.5 lecturer feedback)
│  ├─ 03-requirements/         # T1.2
│  ├─ 04-analysis/             # T1.3
│  ├─ 05-design/               # T1.4
│  ├─ 06-ui-ux/                # T1.5
│  ├─ 07-implementation/       # T2.x, T3.x notes
│  ├─ 08-testing/              # T3.4
│  └─ 09-final/                # T3.5
├─ src/
│  ├─ <Solution>.sln
│  ├─ <Project>.DAL/           # Entities, Enums, DbContext, Migrations, Seed
│  ├─ <Project>.BLL/           # Interfaces, Services, Dtos, Common
│  ├─ <Project>.Web/           # Controllers, ViewModels, Views, wwwroot, Resources, Program.cs
│  └─ <Project>.Tests/         # Unit + integration + security tests
├─ CONTRIBUTING.md
├─ README.md
└─ SMART_CENTER_PROJECT_CONTEXT.md
```

---

## 2. Git Branching & Workflow

- **Protected Branches:**
  - `main`: Stable phase releases only (tagged `phase-1-complete`, `phase-2-complete`, `phase-3-complete`).
  - `develop`: Integration branch where all completed task PRs merge.
- **Feature Branches:**
  - Format: `feature/<task-id>-<short-name>` (lowercase kebab-case after the task ID, e.g., `feature/T2-4-assessment`, `feature/T1-1-planning-repo`).
  - Always branch from up-to-date `develop`:
    ```powershell
    git checkout develop
    git pull origin develop
    git checkout -b feature/T2-4-assessment
    ```
- **Rules:**
  - **Never commit directly** to `main` or `develop`.
  - **Never merge your own PR**; at least one teammate must review and approve.
  - Pull `origin develop` at least once per working day to catch upstream merges early.
  - Only modify files listed under **"You own"** in your task card (plus your own tests and docs). Cross-task dependencies go strictly through shared BLL interfaces (`Part 5.4`).

---

## 3. Commit & Pull Request Conventions

### 3.1 Commit Messages
Use Conventional Commits scoped by Task ID:
```text
<type>(<task-id>): <concise imperative summary>
```
Examples:
- `feat(T2.4): add quiz attempt server-side timer`
- `fix(T2.5): prevent overpayment on installment settlement`
- `docs(T1.3): add sequence and state diagrams`
- `test(T2.3): add unit tests for QR attendance upsert`

Common types: `feat`, `fix`, `docs`, `style`, `refactor`, `test`, `chore`.

### 3.2 Issues & PRs
- Each of the 15 task cards has a GitHub Issue named `[Tx.y] <Task Title>` and labeled by phase (`phase-1`, `phase-2`, `phase-3`).
- Every PR targets `develop`, uses `.github/PULL_REQUEST_TEMPLATE.md`, and references its issue with `Closes #<number>`.
- Board columns: `Backlog → To Do → In Progress → In Review → Testing → Done` (WIP limit: 2 per member).

---

## 4. Coding Standards (Part 10 & Part 13)

### 4.1 Naming & Architecture
- **Identifiers:** English, `PascalCase` for types/methods/properties; async methods end with `Async`.
- **Layers (3-tier strict):**
  - `Views` → ViewModels, DTOs, Helpers, Constants *(never Entities or `DbContext`)*.
  - `Controllers` → BLL Service **Interfaces**, ViewModels, DTOs, Constants *(thin controllers; never `DbContext` or EF Core)*.
  - `Services (BLL)` → `DbContext`/Entities/Enums (DAL), other Service Interfaces, DTOs, `ICurrentUserService` *(never `IActionResult`, `ViewBag`, or `HttpContext`)*.
  - `Entities / Enums` → zero upward dependencies.
- **Existing Codebase:** Extend the existing baseline; **never** rename existing entity or table names.

### 4.2 Correctness, Security & Quality Rules
- **Statuses:** Stored exclusively as enums in the single DAL `Enums` folder; never use magic status strings. Display names must be resource-backed.
- **Validation:** Data annotations on ViewModels **plus** server-side validation (`BR-xx`) in BLL services **plus** DB constraints.
- **Authorization:** `[Authorize(Roles = ...)]` (using role constants) on every controller/action **and** record-level ownership checks (`IOwnershipService` / `BR-07`) inside BLL services.
- **Forms & Requests:** Every POST requires `[ValidateAntiForgeryToken]` and follows Post-Redirect-Get. No GET action may mutate data.
- **Async & Concurrency:** Never use `.Result` or `.Wait()`. Protect `Payment`, `Grade`, `QuizAttempt`, and `AssignmentSubmission` with `RowVersion` optimistic concurrency (`DbUpdateConcurrencyException` → Conflict).
- **Transactions:** Managed inside BLL services only. `INotificationService` and `IAuditService` add rows to the shared scoped `DbContext` and **never** call `SaveChanges`—the calling use-case service saves once.
- **Money & Dates:** Money is `decimal(18,2)` only. Store all dates in **UTC**; display in **Cairo time** using one shared formatter.
- **EF Core & Pagination:** Use `AsNoTracking()` with `Select` DTO projections for reads; avoid lazy loading; paginate all lists (`PagedResult<T>`, default `10`, max `50`).
- **Localization:** Never hard-code visible UI strings; add Arabic (`.ar.resx`, default RTL) and English (`.en.resx`, LTR) keys together.
- **AI Privacy Rule:** All AI calls route through `IAiService`. Never send student personal data (names, phones, emails, parent info) to any external LLM API.
- **Testing:** Write xUnit unit tests (happy path + failure path) for every BLL service you create or extend.

---

## 5. Database Ownership & Migrations (Part 10.4)

- Developers maintain **local SQL Server** databases synced via **EF Core Migrations + `DbSeeder`** (never share raw `.mdf`/`.bak` files as source).
- **Phase 2:** Only **T2.1** creates/edits the initial Phase-2 migration (containing all Appendix C entities and fields), merged to `develop` first. Other tasks needing a schema adjustment must open a GitHub Issue using the `schema-change` template.
- **Phase 3:** Any required schema adjustment is a small, dedicated migration reviewed by the whole team before merging.
- After every `git pull`: run `dotnet ef database update`.

---

## 6. Secrets & Uploads

- **Never commit** connection strings, SMTP passwords, Paymob keys, or AI API keys.
- Use `dotnet user-secrets` locally for `ConnectionStrings:DefaultConnection`, `Smtp:*`, `Paymob:*`, and `AI:ApiKey`.
- Uploaded files belong in `wwwroot/uploads/<type>/` (git-ignored) using randomized filenames, validated extensions/content types, and authorized controller download endpoints for private files.

---

## 7. HANDOFF Block & Cross-Task `TODO` Markers

Place a `HANDOFF` comment block at the top of every main class you create or finish:

```csharp
// ═══════════ HANDOFF ═══════════════════════════════════
// Task:        T2.4 | Owner: <name> | Status: IN-PROGRESS | DONE
// What exists: Quiz attempt start/save/submit with server-side timer
// What is left:// TODO(T3.1): send quiz-result notification through INotificationService
// Depends on:  T2.1 (entities, INotificationService), T2.2 (groups)
// Used by:     T3.2 (dashboards), T3.3 (risk score uses grades)
// How to test: Log in as student1, open published quiz, start, reload, submit
// Notes:       Timer is enforced on the server; late saves are rejected
// ═══════════════════════════════════════════════════════
```

Use `// TODO(Tx.y): <description>` for any work belonging to another task so teammates can search `TODO(T`.

---

## 8. Definition of Done (Every PR)

- [ ] Solution builds with zero warnings (`dotnet build`), all tests pass (`dotnet test`), and `dotnet format` is clean.
- [ ] Only files owned by your task (plus your tests/docs) were modified.
- [ ] Layering and coding rules (Parts 10 & 13) followed with zero forbidden dependencies.
- [ ] Role authorization and record-level ownership checks implemented.
- [ ] Arabic and English resource strings added; RTL and LTR layouts verified.
- [ ] `IAuditService` / `INotificationService` hooks wired where required by Parts 4.8–4.9.
- [ ] `HANDOFF` block and `TODO(Tx.y)` markers updated.
- [ ] Happy path and at least one failure path verified via automated or documented manual tests.
- [ ] Relevant docs updated and PR template completed.
