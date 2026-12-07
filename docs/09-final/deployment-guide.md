# Deployment Guide — Regular ASP.NET Shared Hosting

> **Task:** `T3.5` — Final Documentation and Delivery  
> **Target Environment (`D-10`, `Part 5.7`):** Regular ASP.NET shared hosting (IIS) with Microsoft SQL Server. No Docker, no CI/CD server, no always-on background worker.

---

## 1. Pre-Deployment Checklist

1. Confirm solution builds cleanly in Release mode:
   ```powershell
   dotnet restore src/SmartCenter.sln
   dotnet build src/SmartCenter.sln -c Release --no-restore
   dotnet test src/SmartCenter.sln -c Release --no-build
   ```
2. Back up the target SQL Server database before applying migrations.
3. Verify `appsettings.json` contains **zero** production passwords, API keys, or connection strings.

---

## 2. Publish the Web Application

```powershell
dotnet publish src/SmartCenter.Web/SmartCenter.Web.csproj -c Release -o ./publish
```

Upload the contents of `./publish` to your shared host root (`httpdocs` / `wwwroot`) via **FTP** or **Web Deploy** (from Visual Studio or Plesk/cPanel).

---

## 3. Shared Host Configuration Panel

Configure the following environment variables / application settings in the hosting control panel (replacing `dotnet user-secrets` used in local development):

- `ASPNETCORE_ENVIRONMENT` = `Production`
- `ConnectionStrings__DefaultConnection` = `<Host SQL Server connection string>`
- `Smtp__Host`, `Smtp__Port`, `Smtp__User`, `Smtp__Password`, `Smtp__FromEmail`, `Smtp__UseSsl`
- `Paymob__UseMock` = `true` *(or `false` with `Paymob__ApiKey`, `Paymob__HmacSecret`, `Paymob__IntegrationId`, `Paymob__IframeId`)*
- `AI__Mode` = `Local` *(or `Advanced` with `AI__ApiKey`)*

---

## 4. Database Setup & Migrations

1. Generate an idempotent SQL script from EF Core (recommended when shared hosts restrict direct remote `dotnet ef` access):
   ```powershell
   dotnet ef migrations script --idempotent --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web -o ./publish/schema.sql
   ```
2. Execute `schema.sql` against the host SQL Server database via the host's SQL Manager / SSMS.
3. In `Production`, `DbSeeder` does **not** auto-seed demo accounts (`Program.cs` runs `DbSeeder` in `Development` only). Create the initial `Center` row (`Id = 1`) and `Admin` account securely on first setup.

---

## 5. File Storage & Permissions (`BR-15`)

Ensure the IIS application pool identity has **Read/Write** permissions on:
- `wwwroot/uploads/logos/`
- `wwwroot/uploads/photos/`
- `wwwroot/uploads/lectures/`
- `wwwroot/uploads/submissions/`

---

## 6. Operational Notes (Shared Hosting Limits)

- **No Always-On Worker (`BR-12`):** Overdue installment/subscription evaluation runs idempotently **on request** when finance/dashboard pages load—no Windows Service or Hangfire daemon is needed.
- **Backup & Restore (`FR52`, `NFR5`):**
  - Admins can download a JSON snapshot from `/Backup` (`BackupController`).
  - Rely on the hosting provider's daily SQL Server `.bak` snapshot for full disaster recovery, and verify restore on a staging DB before major schema changes.
