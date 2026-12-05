# Foundation Implementation Handoff (`T2.1`)

> **Task:** `T2.1` — Foundation, Security and Shared Services *(Merge First)*  
> **Announcement:** **Schema v1 entities, enums, DbSeeder, Identity/security, localization, and shared BLL interfaces are ready for `T2.2`–`T2.5` and Phase 3.**

---

## 1. Solution Structure (`src/SmartCenter.sln`)

- `src/SmartCenter.DAL`: `Entities/` (all Part 7.1 + Part 7.2 entities), `Enums/` (24 enums), `Data/ApplicationDbContext.cs` (`CenterId = 1` enforcement, UTC timestamps, `DeleteBehavior.Restrict`, `decimal(18,2)`, `RowVersion`, indexes), `Data/ApplicationDbContextFactory.cs`, `Seed/DbSeeder.cs`.
- `src/SmartCenter.BLL`: `Common/` (`ServiceResult`, `PagedResult<T>`, Options), `Dtos/`, `Interfaces/` (all Part 5.4 shared contracts + T2.1 services), `Services/`.
- `src/SmartCenter.Web`: `Constants/`, `Helpers/` (`CairoTimeHelper`, `CurrencyHelper`, `UploadValidationHelper`, `CenterBrandingActionFilter`), `Resources/` (`SharedResource.ar.resx` default RTL, `SharedResource.en.resx` LTR), `Services/` (`CurrentUserService`, `AppClaimsPrincipalFactory`), `Authorization/` (`AssistantPermissionHandler`), Controllers & Razor Views (`Account`, `Culture`, `Settings`, `Users`, `RegistrationRequests`, `AuditLogs`, `Home`, `Dashboard`, `Notifications`).
- `src/SmartCenter.Tests`: `FoundationTests.cs` (xUnit + EF Core InMemory + Moq).

---

## 2. Shared BLL Contracts Ready for `T2.2`–`T3.3`

| Interface | T2.1 Status | Usage Notes |
|---|---|---|
| `ICurrentUserService` | Working (`CurrentUserService`) | Reads `UserId`, `Email`, `RoleName`, `StudentId`, `ParentId`, `TeacherId`, `AssistantId` from claims. |
| `IOwnershipService` | Working (`OwnershipService`) | Call before any by-ID read/mutation (`BR-04`, `BR-07`, `BR-14`). |
| `IAuditService` | Working (`AuditService`) | Call `Stage(...)` inside your service; **do not** expect it to call `SaveChangesAsync()`. |
| `INotificationService` | Base In-App Working (`NotificationService`) | Call `StageInApp(...)` inside your service; `T3.1` extends with SMTP + `wa.me`. |
| `IAiService` | Working Stub (`AiServiceStub`) | Safe `Local` stub logging `AiRequestLog`; `T3.3` replaces with full AI providers. |
| `IEmailSender` | Dev Logging Stub (`DevEmailSender`) | Safe dev stub; `T3.1` replaces with MailKit SMTP. |
| `IPdfService` | Interface Only | `T2.5` implements receipts; `T3.2` implements reports & progress PDF. |
| `IPaymentGateway` | Interface Only | `T3.1` implements Paymob Sandbox & Mock adapters. |

---

## 3. Seeded Demo Accounts (Development Only — `DbSeeder`)

All demo accounts share the development password `Demo@12345`:
- **Admin:** `admin@smartcenter.local`
- **Teachers:** `teacher1@smartcenter.local`, `teacher2@smartcenter.local`
- **Assistant:** `assistant1@smartcenter.local` (`CanTakeAttendance=true`, `CanRecordPayments=true`, `CanViewStudents=true`)
- **Parents:** `parent1@smartcenter.local` (linked to `student1`, `student2`), `parent2@smartcenter.local` (linked to `student3`, `student4`)
- **Students:** `student1@smartcenter.local` (good attendance/grades/paid), `student2@smartcenter.local`, `student3@smartcenter.local` (absences/low grades/missed homework/overdue), `student4@smartcenter.local`

---

## 4. Migration & Run Commands (After NuGet Restore)

```powershell
dotnet restore src/SmartCenter.sln
dotnet build src/SmartCenter.sln
dotnet ef migrations add SchemaV1 --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
dotnet ef database update --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
dotnet test src/SmartCenter.sln
```
