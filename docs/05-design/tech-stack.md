# Technology Stack & License Rationale

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 1.5, 3.2, 5.2, 5.7), `docs/01-planning/project-plan.md` (§5)

---

## 1. Selection Criteria

All technology choices satisfy the project's binding constraints:
1. **Baseline Compatibility (`Part 5.1`, `D-04`):** Extends the existing **ASP.NET Core MVC + EF Core + SQL Server + ASP.NET Identity** baseline without rewriting.
2. **Zero Monetary Budget (`Part 1.5`):** **0 EGP** licensing cost for tools, libraries, and academic demo integrations.
3. **Egyptian Shared-Hosting & RTL Reality (`D-10`, `D-12`, `Part 5.7`):** Runs on regular ASP.NET shared hosting without Docker, cloud-proprietary storage, or always-on background workers, and supports Arabic RTL out of the box.

---

## 2. Core Platform & Application Stack

| Layer / Concern | Selected Technology | Rationale | Alternatives Considered & Rejected |
|---|---|---|---|
| **Web Framework** | **ASP.NET Core MVC (C#)** + Razor Views | Matches the existing baseline (`D-04`); server-rendered MVC keeps shared-host deployment simple, supports `[Authorize]` + `[ValidateAntiForgeryToken]` natively, and enables thin JSON endpoints (`JsonResult`) where interactivity is needed. | React/Angular SPA (unnecessary build/CORS complexity; breaks baseline `Part 5.1`), .NET Framework MVC (outdated; baseline is Core). |
| **UI & Styling** | **Bootstrap 5 (RTL + LTR)** + Vanilla JS + `fetch` | Built-in `bootstrap.rtl.min.css` supports Arabic (`dir="rtl"`, default) and English (`dir="ltr"`) cleanly (`D-12`, `NFR6`); Vanilla JS avoids npm/bundler dependency on shared hosting while handling QR scanning, quiz autosave, and notification bell polling. | Tailwind / custom CSS frameworks (requires Node build pipeline; conflicts with `T1.5` kit rule). |
| **ORM & Database** | **Entity Framework Core + Microsoft SQL Server (Code-First)** | Native to the baseline (`Part 5.1`); Code-First migrations + `DbSeeder` keep all 5 developers synchronized without sharing `.mdf`/`.bak` files (`Part 10.4`), and SQL Server is standard on ASP.NET shared hosts (`D-10`). | Dapper-only (slows schema/migration governance), PostgreSQL/MongoDB (incompatible with baseline and typical ASP.NET shared hosts). |
| **Auth & Security** | **ASP.NET Core Identity (Cookie Auth)** | Already wired in baseline; provides PBKDF2 password hashing, account lockout (`NFR2`), email reset tokens (`FR1`), role claims, and seamless `ICurrentUserService` integration. | Custom auth tables (insecure), JWT-only (unnecessary for server-rendered MVC). |
| **Localization** | **`.ar.resx` / `.en.resx` + `IStringLocalizer` + RequestLocalization** | Built into ASP.NET Core; guarantees single-source enum display names (`Part 7.3`, `Part 10.1`) and zero hard-coded view strings (`D-12`). | Hard-coded bilingual views (duplicates markup and violates `Part 10.1`). |
| **Testing** | **xUnit + Moq / NSubstitute + EF Core InMemory / SQLite** | Standard .NET testing stack; allows fast BLL unit tests (`Part 10.2`) and relational constraint/transaction integration tests (SQLite) without requiring live SQL Server in unit runs. | Manual testing only (fails `NFR7` & `T3.4` gates). |

---

## 3. Approved Third-Party Libraries & Verified License Terms (`Part 5.2`, `T1.4 #3`)

Per `Part 0` (*"Do not add new NuGet packages without team confirmation; approved packages are in Part 7.2 / Part 5.2"*), the platform relies strictly on the following four approved third-party NuGet libraries plus standard browser JS QR decoding:

| Library | Role in Platform | License & Verified Terms | Compliance Notes for This Project |
|---|---|---|---|
| **`QuestPDF` (Community)** | Generates PDF `Receipt` documents (`T2.5`, `FR31`), `Parent` Student Progress Report PDFs (`T3.2`, `FR43`), and tabular PDF reports (`T3.2`, `FR42`) behind `IPdfService`. | **QuestPDF Community License** *(not an OSI-approved MIT license)*: **Free** for individuals, businesses, and startups with **annual gross revenue under \$1,000,000 USD**, and **free for academic institutions, charities, and OSI open-source projects** regardless of revenue. Commercial companies ≥ \$1,000,000 USD/year, publicly traded companies, and non-academic government entities require a paid Professional/Enterprise license (with a 90-day transition window if revenue crosses the threshold). | **Compliant:** Academic DEPI graduation project and small/medium Egyptian tutoring centers (< \$1M USD annual revenue) qualify cleanly under the free Community tier. Configure `QuestPDF.Settings.License = LicenseType.Community;` at startup and verify license scope in technical docs (`T3.5`). |
| **`ClosedXML`** | Imports bulk `Student` `.xlsx` spreadsheets (`T2.2`, `FR8`) and exports Financial, Attendance, and Performance Excel reports (`T3.2`, `FR42`). | **MIT License** (OSI-approved permissive open-source license). Allows free commercial/academic use, modification, and distribution provided the copyright and MIT license notice are retained. | **Compliant:** Zero cost, no revenue cap, and no Office/COM Interop dependency on shared hosting. |
| **`QRCoder`** | Generates unique `Student` QR ID card images/payloads (`T2.2`, `FR5`) for door attendance check-in (`T2.3`, `FR17`). | **MIT License** (OSI-approved permissive open-source license). Free for commercial and academic use with copyright notice retention. | **Compliant:** Pure managed .NET generation; requires no external web service or paid API. |
| **`MailKit`** | Sends SMTP emails via `IEmailSender` (`T3.1`, `FR1`, `FR3`, `FR37`, `Part 4.9`) using free/demo SMTP credentials (e.g., Gmail App Password). | **MIT License** (OSI-approved permissive open-source license). Free for commercial and academic use with copyright notice retention. | **Compliant:** Microsoft's officially recommended replacement for legacy `SmtpClient`, with full TLS/SSL support on shared hosting. |
| **Browser JS QR Scanner** *(e.g., `html5-qrcode`)* | Decodes student QR ID cards in the browser camera (`UC-06`, `FR17`) and posts to `POST /Attendance/QrCheckIn`. | Loaded client-side via `wwwroot/lib/` or vetted static asset (verify Apache-2.0 / MIT license of selected JS package in `T1.5`/`T2.3`). | Eliminates dedicated barcode scanner hardware (`R-06`); manual quick-search remains fallback. |

---

## 4. External Integration Adapters (Demo-Safe)

| Integration | Abstraction | Production / Demo Mode | Fallback Strategy |
|---|---|---|---|
| **Payments (`D-07`)** | `IPaymentGateway` | **Paymob Sandbox** (test API key + HMAC secret) | Built-in **Mock Adapter** (`Paymob:UseMock = true` or selected provider) enables full checkout + HMAC webhook + idempotency demos offline without merchant credentials. |
| **AI (`D-05`, `D-06`)** | `IAiService` | **`Local` Mode (default):** deterministic offline C# algorithms (Risk Score, extractive summary, key-term MCQ/T-F, weak-topic study plan) | **`Advanced` Mode (optional):** Gemini free-tier REST API (zero PII sent); any missing key, timeout, or HTTP error automatically falls back to `Local`. |
| **WhatsApp (`D-08`)** | URL Builder (`INotificationService`) | Prefilled `https://wa.me/<phone>?text=<encoded>` one-click links (`FR39`) | Official WhatsApp Business API explicitly excluded (`Part 3.3`). |
