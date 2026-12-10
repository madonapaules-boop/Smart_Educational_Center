# Database Package — Smart Educational Center (`SmartCenterDb`)

This directory contains the database creation script and Entity Relationship Diagrams (ERD) for the **Smart Educational Center Management Platform**.

## Contents

| Artifact | Path | Description |
|---|---|---|
| **Idempotent SQL Script** | [SmartCenterDb.sql](SmartCenterDb.sql) | Complete SQL Server DDL script generated from EF Core migration `20261208162908_SchemaV1` (`--idempotent`) |
| **EF Core Migrations** | [src/SmartCenter.DAL/Migrations/](../src/SmartCenter.DAL/Migrations/) | Code-First `ApplicationDbContext` migrations and snapshot |
| **ERD Part 1 — People & Academic** | [erd/erd-01-people-academic.png](erd/erd-01-people-academic.png) | Center, Users, Students, Parents, Teachers, Assistants, Terms, Courses, Rooms, Groups, Sessions, Attendance |
| **ERD Part 2 — Assessment, Finance & AI** | [erd/erd-02-assessment-finance-ai.png](erd/erd-02-assessment-finance-ai.png) | Lectures, Assignments, Question Bank, Quizzes, Grades, Subscriptions, Payments, Payouts, Notifications, AI Risk |
| **Full Schema Dictionary** | [docs/05-design/database-schema.md](../docs/05-design/database-schema.md) | Detailed table definitions, constraints, indexes, and concurrency tokens |

---

## Option A: Run via EF Core CLI (Recommended for Local Development)

```powershell
dotnet ef database update --project src/SmartCenter.DAL --startup-project src/SmartCenter.Web
```

On first startup in `Development`, `DbSeeder` automatically creates demo data for `CenterId = 1` (5 roles, 2 terms, groups, sessions, attendance, quizzes, subscriptions, installments, and demo accounts).

## Option B: Run via SQL Server Management Studio (SSMS) / `sqlcmd`

1. Create an empty database named `SmartCenterDb` (or run against your target SQL Server database).
2. Execute [`SmartCenterDb.sql`](SmartCenterDb.sql). The script is idempotent and checks `__EFMigrationsHistory` before applying tables and constraints.
