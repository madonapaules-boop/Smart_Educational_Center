# Bug Report Log & Fixes — Smart Educational Center Platform

> **Task:** `T3.4` — Testing and Quality Assurance  
> **Policy:** Bugs discovered during `T3.4` QA were fixed directly in the owning layer with regression tests added to prevent recurrence.

---

## Summary

| Total Logged | Fixed & Verified | Open |
|---|---|---|
| **9** | **9** | **0** |

---

## Bug Log

| Bug ID | Severity | Owning Task | Area / File | Summary & Root Cause | Fix Applied | Verification Test | Status |
|---|---|---|---|---|---|---|---|
| **BUG-001** | High | `T2.1`, `T3.1`, `T3.2` | `AccountController.cs`, `ParentController.cs`, `ReportsController.cs` | `AccessDenied()` returned `Error403` view with HTTP `200 OK`; `ParentController.Receipt` and `ReportsController` returned error views directly without setting HTTP `403`/`404` status codes, masking authorization failures from HTTP clients and security checks. | Set `Response.StatusCode = StatusCodes.Status403Forbidden` in `AccountController.AccessDenied()`; returned `StatusCode(403)` / `StatusCode(404)` in `ParentController` and `ReportsController`. | `T3_4_SecurityTests.Rbac_UnauthenticatedAndCrossRoleEndpoints_AreProperlyRestricted` & `ParentIsolation_...` | **Fixed & Verified** |
| **BUG-002** | High | `T2.1` | `UploadValidationHelper` (`FormattingAndUploadHelpers.cs`) | `SaveValidatedFileAsync` only checked `image/` prefix when `imageOnly: true` and did not reject dangerous or null MIME types (`application/x-msdownload`, `image/svg+xml`, `text/html`, `application/javascript`) for document uploads (`BR-15`). | Added `DisallowedContentTypes` blocklist, normalized MIME parameter stripping, rejected blank/null MIME types, and null-guarded `FileName`. | `T3_4_SecurityTests.UploadValidation_BlocksDangerousFilesOverHttpAndHelpers_AndPreventsPathTraversal` | **Fixed & Verified** |
| **BUG-003** | Medium | `T3.1` | `PaymentWebhookController.cs` | `MockCheckout` and `MockComplete` were decorated only with `[Authorize]` (allowing `Teacher`/`Assistant` access) and did not return `404` when mock gateway mode was disabled. | Restricted `[Authorize(Roles = "Admin,Parent,Student")]` and gated both actions on `IsMockEnabled`. | `T3_4_IntegrationFlowTests.ParentPortal_OnlineMockPayment_WebhookIdempotency_AndProgressPdf_WorkEndToEnd` & `T3_4_SecurityTests` | **Fixed & Verified** |
| **BUG-004** | Medium | `T2.1`, `T3.1` | `OnlinePaymentService.cs`, `RegistrationRequestService.cs`, `UserManagementService.cs` | Services called `_db.Database.BeginTransactionAsync()` unconditionally, throwing `InvalidOperationException` under EF Core InMemory unit test contexts. | Switched to `TransactionHelper.BeginIfRelationalAsync(_db, ct)` and conditional `if (tx != null) await tx.CommitAsync(ct)`. | `T3_4_RemainingBllUnitTests` & `T3_1_NotificationsParentPaymentTests` | **Fixed & Verified** |
| **BUG-005** | Medium | `T2.1` | `Program.cs` | Startup seeding called `MigrateAsync()` without checking if any EF migrations were registered in the assembly, failing when initializing fresh `EnsureCreatedAsync` test databases. | Checked `db.Database.GetMigrations().Any()` before calling `MigrateAsync()` vs `EnsureCreatedAsync()`. | All `T3_4_IntegrationFlowTests` & `T3_4_SecurityTests` | **Fixed & Verified** |
| **BUG-006** | High | `T2.1` | `ApplicationDbContext.cs` | `[Timestamp]` `RowVersion` byte arrays caused `SQLite Error 19: NOT NULL constraint failed: AssignmentSubmissions.RowVersion` when seeding/saving under SQLite because SQLite has no built-in `rowversion` generator. | When `Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite"`, configured `RowVersion` as `ValueGenerated.Never` in `OnModelCreating` and populated fresh 8-byte tokens on `Added`/`Modified` in `ApplyConventions()`, preserving SQL Server `rowversion` and optimistic concurrency. | All 24 `T3_4_IntegrationFlowTests` & `T3_4_SecurityTests` | **Fixed & Verified** |
| **BUG-007** | High | `T1.5`, `T2.1` | `HomeController.cs` | `HomeController.StatusCode(int code)` had `[HttpGet]`. Because `UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}")` preserves the original HTTP verb, any `POST` returning `400` (missing CSRF token) or `403` (IDOR check on `POST /Parent/PayDue`) failed re-execution with `405 Method Not Allowed`. | Replaced `[HttpGet]` with `[AllowAnonymous]` and `[IgnoreAntiforgeryToken]` on `HomeController.StatusCode`. | `T3_4_SecurityTests.ParentIsolation_...`, `AntiForgery_...`, `T3_4_IntegrationFlowTests.AiAndAdminTools_...` | **Fixed & Verified** |
| **BUG-008** | Critical | `T2.1` | `UserManagementService.cs` | `GetUsersAsync` projected to positional record `new UserListItemDto(...)` before applying `.Where(...)` and `.OrderByDescending(...)`, causing EF Core 10 relational SQL translation to fail with `InvalidOperationException` (`500` on `GET /Users`). | Applied `.Where()`, `CountAsync()`, `.OrderByDescending()`, `.Skip()`, and `.Take()` on an anonymous projection before constructing `UserListItemDto`. | `T3_4_SecurityTests.DeactivatedUser_RejectedAtLogin_AndRepeatedFailuresTriggerLockout` | **Fixed & Verified** |
| **BUG-009** | Medium | `T3.2` | `PublicSiteService.cs` | `GetScheduleAsync` executed `.OrderBy(gs => gs.DayOfWeek).ThenBy(gs => gs.StartTime)` in SQL, throwing `NotSupportedException` on SQLite (`TimeSpan` ordering). | Materialized the schedule DTO list via `ToListAsync(ct)` and ordered by `DayOfWeek`, `StartTime` in memory. | `T3_4_IntegrationFlowTests.PublicWebsite_BrowsingHasZeroPii_AndRegistrationApprovalFlow_WorksEndToEnd` & `T3_4_PerformanceTests` | **Fixed & Verified** |
