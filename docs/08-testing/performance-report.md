# Host Performance Check Report — Smart Educational Center Platform

> **Task:** `T3.4` — Testing and Quality Assurance  
> **Target Requirement:** `NFR1` — Typical MVC pages respond in **< 2,000 ms** under concurrent usage, using `AsNoTracking()`, DTO projections, database indexes, and pagination (`default 10`, `max 50`).

---

## 1. Benchmark Environments

1. **Live Kestrel + SQL Server `(localdb)\MSSQLLocalDB` Host:**
   - Process: `dotnet run --no-build -- --environment Development --urls http://127.0.0.1:5189`
   - Database: SQL Server LocalDB (`SmartCenterDb`), seeded via `DbSeeder.SeedAsync`
   - Workload: Warm-up pass followed by **105 concurrent HTTP GET requests** (15 rounds × 7 concurrent authenticated & anonymous endpoints).
2. **Automated CI/Regression Host (`T3_4_PerformanceTests`):**
   - Host: `WebApplicationFactory<Program>` backed by file-based SQLite (`Mode=ReadWriteCreate`)
   - Workload: Warm-up pass followed by **105 concurrent requests** (15 rounds × 7 endpoints), asserting `p95 < 2000 ms`.

---

## 2. Measured Results

### 2.1 Live Kestrel + SQL Server LocalDB (`http://127.0.0.1:5189`)

- **Total Requests:** 105 (0 errors, all HTTP `200 OK`)
- **Overall p50:** **12.4 ms**
- **Overall p95:** **25.1 ms** (vs. `2,000 ms` `NFR1` budget)
- **Overall Max:** **30.6 ms**

| Endpoint | Role / Auth | Avg (ms) | p95 (ms) | Max (ms) | `NFR1` (< 2000 ms) |
|---|---|---|---|---|---|
| `GET /` (Public Home) | Anonymous | 10.5 | 20.4 | 20.4 | **Pass** |
| `GET /Home/Schedule` (Public Schedule) | Anonymous | 10.4 | 25.1 | 25.1 | **Pass** |
| `GET /Dashboard` (Admin Dashboard) | Admin | 17.9 | 28.3 | 28.3 | **Pass** |
| `GET /Students` (Paginated Students) | Admin | 14.1 | 25.5 | 25.5 | **Pass** |
| `GET /Quizzes` (Student Quizzes) | Student | 15.9 | 28.3 | 28.3 | **Pass** |
| `GET /Parent/Dues` (Parent Dues & Overdue Eval) | Parent | 11.6 | 22.0 | 22.0 | **Pass** |
| `GET /AiInsights` (AI Risk Insights) | Admin | 14.0 | 30.6 | 30.6 | **Pass** |

### 2.2 Automated Regression Benchmark (`T3_4_PerformanceTests`)

- **Total Requests:** 105 (0 errors, all HTTP `200 OK`)
- **Overall p50:** **10.6 ms**
- **Overall p95:** **21.4 ms**
- **Overall Max:** **29.2 ms**

| Endpoint | Avg (ms) | p95 (ms) | Max (ms) |
|---|---|---|---|
| `GET /` (Public Home) | 9.3 | 17.0 | 17.0 |
| `GET /Home/Schedule` | 7.3 | 16.5 | 16.5 |
| `GET /Dashboard` | 13.9 | 29.2 | 29.2 |
| `GET /Students` | 12.2 | 25.2 | 25.2 |
| `GET /Quizzes` | 13.0 | 24.7 | 24.7 |
| `GET /Parent/Dues` | 11.7 | 20.9 | 20.9 |
| `GET /AiInsights` | 14.3 | 21.4 | 21.4 |

---

## 3. Observations & Notes

- All 7 tested public and role-scoped routes execute well under the `2,000 ms` threshold (`p95 <= 25.1 ms` on live Kestrel + SQL Server LocalDB).
- Note on scope: these measurements reflect local single-node Kestrel + LocalDB/SQLite performance on the seeded dataset; production shared-hosting latency will depend on host CPU, SQL Server network round-trip, and dataset growth, so pagination (`default 10`, `max 50`) and `AsNoTracking()` projections remain enforced across list queries.
