# Stakeholder Analysis — Smart Educational Center Management Platform

> **Task:** T1.2 — Requirements Gathering  
> **Scope:** Single Egyptian tutoring center (`CenterId = 1`, Decision `D-01`/`D-02`)  
> **Glossary Alignment:** Role names (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) and domain terms match `SMART_CENTER_PROJECT_CONTEXT.md` Part 2.

---

## 1. Stakeholder Overview & Power–Interest Classification

The platform serves **five authenticated human roles**, **prospective visitors**, and **four institutional/system stakeholders** that govern academic evaluation and external integrations.

### 1.1 Power / Interest Matrix

| Stakeholder Group | Category | Interest | Influence | Quadrant / Engagement Strategy |
|---|---|---|---|---|
| **Center Owner / Admin (`Admin`)** | Primary Internal | **High** | **High** | **Manage Closely** — Primary decision-maker, buyer, and full-access operator; defines center rules, finances, schedules, and permissions |
| **Teachers (`Teacher`)** | Primary Internal | **High** | **High** | **Manage Closely** — Core academic producers (content, attendance, assessments, grades); adoption fails if grading/quiz tools add friction |
| **Parents (`Parent`)** | Primary External | **High** | **Medium–High** | **Manage Closely / Keep Satisfied** — Payers and guardians of minor students (`D-14`); demand instant absence alerts, transparent grades, and easy online/receipt tracking |
| **Assistants (`Assistant`)** | Primary Internal | **Medium–High** | **Medium** | **Keep Informed & Empowered** — Front-desk gatekeepers (QR check-in, cash collection); need fast, permission-scoped workflows |
| **Students (`Student`)** | Primary End User | **High** | **Medium** | **Keep Informed & Engaged** — Daily consumers of schedules, lectures, assignments, online quizzes, and study plans; UX must be mobile-friendly and RTL-clear |
| **DEPI Supervisor / Evaluators** | Academic Oversight | **High** | **High** | **Manage Closely** — Grade documentation, traceability, security, offline-first AI honesty (`D-06`), and live demo reliability |
| **Prospective Visitors (`Visitor`)** | External | **Medium** | **Low** | **Inform** — Browse public website and submit `RegistrationRequest` forms |
| **External Services (SMTP, Paymob Sandbox, Optional LLM)** | System Actors | **Low** *(N/A)* | **Medium (Technical)** | **Design Around Constraints** — Graceful fallbacks (Mock payment adapter, offline Local AI mode, optional email) ensure demo resilience (`D-05`, `D-07`, `D-10`) |

```mermaid
quadrantChart
    title Stakeholder Influence vs. Interest Grid
    x-axis Low Interest --> High Interest
    y-axis Low Influence --> High Influence
    quadrant-1 Manage Closely
    quadrant-2 Keep Satisfied
    quadrant-3 Monitor
    quadrant-4 Keep Informed
    "Owner / Admin": [0.92, 0.95]
    "DEPI Evaluator": [0.85, 0.90]
    "Teachers": [0.88, 0.80]
    "Parents": [0.82, 0.70]
    "Assistants": [0.68, 0.52]
    "Students": [0.85, 0.42]
    "Visitors": [0.45, 0.22]
```

---

## 2. Detailed Stakeholder Profiles

### 2.1 Center Owner / Administrator (`Admin`)
- **Description:** Owns or manages the tutoring center; holds full administrative authority across academic setup, people, finance, reporting, AI insights, and system settings (`D-03`).
- **Interest:** **High** — Directly benefits from eliminating paper notebooks, month-end reconciliation delays, schedule conflicts, and revenue leakage.
- **Influence:** **High** — Approves center adoption, configures `Center` branding/currency, sets `Subscription Plan` rules, assigns `Assistant` permissions (`BR-14`), approves `RegistrationRequest` submissions, and controls user activation (`BR-13`).
- **Pain Points (Before):**
  - Spends hours at month-end reconciling cash notebooks, overdue fees, and teacher revenue shares.
  - Discovers room/teacher double-bookings and high student dropout risk too late.
  - No audit trail when grades or payments are edited.
- **Needs & Expectations (After):**
  1. Single dashboard showing student count, today's sessions, attendance rate, monthly income, overdue total, and flagged at-risk students (`FR41`, `FR44`).
  2. Conflict-free scheduling across `Room`, `Teacher`, and `Student` (`FR11`, `FR12`, `BR-02`), plus waitlist automation (`FR14`).
  3. Accurate financial tracking: plans, discounts/scholarships, installments, receipts, overdue reminders, expenses P&L, and teacher payouts (`FR29`–`FR35`).
  4. Governance controls: granular `Assistant` permissions (`FR2`), `AuditLog` (`FR50`), soft delete/restore (`FR51`), and database backup export (`FR52`).
- **Constraints / Privacy Rules:** Must never lose financial/grade history (`D-16`); secrets remain outside committed code (`Part 10.5`).

---

### 2.2 Teachers (`Teacher`)
- **Description:** Subject instructors managing one or more `Group` classes within assigned `Course` offerings.
- **Interest:** **High** — Uses the platform every session to mark attendance, share lectures, assign homework, run online quizzes, and spot struggling students early.
- **Influence:** **High** — Academic quality depends on teacher buy-in; teachers author `Question Bank` items, `Quiz / Exam` assessments, and manual grades.
- **Pain Points (Before):**
  - Sending lecture files/links over cluttered WhatsApp groups where students miss materials.
  - Grading paper quizzes manually and tracking scores in disconnected Excel sheets.
  - No early warning when a student's grades or attendance quietly decline.
- **Needs & Expectations (After):**
  1. Scoped workspace showing **only own groups** (`BR-04`), today's sessions, and a clear weekly calendar (`FR15`, `FR21`).
  2. Fast attendance capture and immediate visibility into attendance rates (`FR16`, `FR18`).
  3. End-to-end learning loop: upload `Lecture` files/video links (`FR20`), manage `Assignment` deadlines & grading (`FR22`), build `Topic`-tagged `Question Bank` items (`FR23`), publish timed `Quiz / Exam` assessments (`FR24`–`FR27`), and review unified `Gradebook` (`FR28`).
  4. Practical AI assistance that saves prep time without surrendering control: AI lecture summarizer (`FR45`), draft question generator requiring teacher review before saving (`FR46`), and explainable `Risk Score` alerts for own groups (`FR44`).
- **Constraints / Privacy Rules:** Strict group isolation (`BR-04`); cannot view or modify other teachers' groups or center-wide financial/admin settings.

---

### 2.3 Assistants (`Assistant`)
- **Description:** Front-desk and operational staff supporting teachers and the owner at the center entrance and reception desk.
- **Interest:** **Medium–High** — Relies on the system during busy rush periods between sessions for fast student check-in and fee collection.
- **Influence:** **Medium** — Influences daily data accuracy (attendance timestamps, payment recording), though constrained by permissions configured by `Admin` (`BR-14`).
- **Pain Points (Before):**
  - Long queues at the door while searching paper lists for student names and payment status.
  - Handwritten receipts that are hard to verify or reconcile later.
- **Needs & Expectations (After):**
  1. Clean operational dashboard with today's sessions and quick student search (`FR41`, `FR5`).
  2. Browser-camera **QR check-in** (`FR17`) and fallback manual attendance (`FR16`) that immediately prevents duplicate marks (`BR-03`).
  3. Fast cash/transfer/wallet payment recording with instant PDF `Receipt` generation (`FR31`) and overdue lookup (`FR32`).
  4. One-click `wa.me` WhatsApp prefilled reminders (`FR39`, `D-08`) when permitted.
- **Constraints / Privacy Rules:** Every action enforces per-assistant permission flags (`CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`, etc. — `BR-14`).

---

### 2.4 Students (`Student`)
- **Description:** Learners (mostly minors in Egyptian preparatory/secondary grades) enrolled in one or more `Group` classes (`D-14`).
- **Interest:** **High** — Uses the platform to attend sessions via QR ID card, access materials, submit homework, take timed quizzes, and track grades and study plans.
- **Influence:** **Medium** — Direct end-users; unclear Arabic RTL UI or unreliable online quizzes (e.g., lost answers on page reload) directly undermines platform trust.
- **Pain Points (Before):**
  - Losing lecture links/PDFs in chat threads or missing assignment deadlines.
  - Uncertainty about current grades, remaining dues, or which topics need revision.
- **Needs & Expectations (After):**
  1. Mobile-responsive Arabic RTL (and English LTR) portal showing personal schedule, QR ID card, and enrolled group content only (`FR5`, `FR15`, `FR21`, `FR53`).
  2. Reliable assignment upload/text submission with clear deadline & `IsLate` transparency (`FR22`, `D-18`).
  3. Fair, resilient online quizzes with visible timer, automatic answer autosave, auto-submit at timeout, and post-grading answer review (`FR25`–`FR27`, `BR-05`, `D-19`).
  4. Personalized AI study plan highlighting weak `Topic` areas (`FR47`), personal `Gradebook`/attendance view, notifications (`FR36`), optional online payment (`FR33`), and feedback survey (`FR40`).
- **Constraints / Privacy Rules:** Sees **only own records** and content of enrolled groups (`BR-04`, `NFR3`); personal data is never transmitted to external AI APIs (`BR-17`, `NFR9`).

---

### 2.5 Parents (`Parent`)
- **Description:** Guardians financially responsible for tuition and supervising one or more minor students (`D-03`, `D-14`).
- **Interest:** **High** — Paying customers who demand timely visibility into attendance, academic progress, and fee balances.
- **Influence:** **Medium–High** — In Egyptian tutoring centers, parents decide whether to continue or withdraw a student; their trust drives center retention.
- **Pain Points (Before):**
  - Finding out weeks late that a child skipped sessions or failed quizzes.
  - No clear record of paid installments, remaining balance, or official receipts.
- **Needs & Expectations (After):**
  1. Dedicated read-only + payment portal (`D-03`) displaying **only linked children** (`FR6`, `BR-04`, `NFR3`).
  2. Automatic absence alerts (`FR19`, `D-20`) and payment due/overdue reminders via in-app, email, and optional WhatsApp (`FR32`, `FR36`, `FR37`).
  3. Clear view of each child's attendance rate, quiz/assignment grades, teacher feedback, and downloadable **Student Progress Report PDF** (`FR43`).
  4. Transparent dues/installment breakdown, sandbox online payment (`FR33`), and downloadable PDF receipts (`FR31`).
- **Constraints / Privacy Rules:** Strictly read-only on academic data; cannot view any unlinked student (`BR-04`, `BR-07`, `NFR3`).

---

### 2.6 Visitors & External / System Stakeholders (Context for T1.3 & T1.4)

| Stakeholder | Role / Nature | Key Needs & Interactions |
|---|---|---|
| **Public Visitor (`Visitor`)** | Unauthenticated prospective student/parent | Views center overview, courses, teachers, public schedule, and contact details (`FR54`); submits `RegistrationRequest` (`FR3`). |
| **DEPI Instructor / Evaluator** | Project supervisor & grading authority | Requires complete, consistent documentation (`T1.1`–`T1.5`), traceable tests (`T3.4`), honest offline AI labeling (`D-06`), shared-host compatibility (`D-10`), and clean live demo. |
| **SMTP Email Service (`MailKit`)** | External system actor | Delivers password-reset links (`FR1`), registration decisions (`FR3`), absence alerts (`FR19`), receipts (`FR31`), and key academic/payment emails (`FR37`). |
| **Payment Gateway (`Paymob Sandbox / Mock`)** | External system actor | Processes test online payments and sends HMAC-signed webhooks (`FR33`, `BR-11`, `D-07`). |
| **AI Provider (`Local` / Optional `Gemini LLM`)** | Internal / external system actor | Computes offline `Risk Score`, extractive summaries, draft MCQs, and study plans (`FR44`–`FR48`); falls back to `Local` if `Advanced` fails (`BR-17`, `NFR9`). |

---

## 3. Stakeholder Conflict Resolution & Design Trade-offs

| Potential Conflict | Resolution Captured in Requirements |
|---|---|
| **Speed at the door (Assistants) vs. Financial/Data Security (Admin)** | Granular per-assistant permission flags (`FR2`, `BR-14`), `RowVersion` concurrency (`BR-10`), and mandatory `AuditLog` (`FR50`, `BR-16`). |
| **Parent visibility vs. Minor student privacy** | `ParentStudent` linkage enforced on every service query (`BR-04`, `BR-07`, `NFR3`); parents are read-only + pay (`D-03`). |
| **Rich AI automation vs. Teacher control & zero budget** | Offline-first `Local` AI (`FR44`–`FR48`, `D-05`), transparent reason strings on `Risk Score`, and mandatory teacher review before saving AI-generated questions (`FR46`). |
| **Broad feature wishlist vs. 5-person DEPI timeline** | Strict MoSCoW prioritization (`27 Must`, `18 Should`, `9 Could`) so all core workflows (`Must`) ship reliably first. |
