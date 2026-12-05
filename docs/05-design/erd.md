# Entity-Relationship Diagrams (ERD) — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 2, 4.7, 7.1–7.5, `D-01`, `D-02`, `D-15`, `D-16`), `docs/04-analysis/diagrams/dfd-01-level1.mmd` (`D1`–`D8`)

---

## 1. Overview & Modeling Conventions

To keep all **37 tables** (15 baseline entities from `Part 7.1` + 22 Appendix C entities from `Part 7.2`) legible for `T2.1` implementation and `T3.5` presentation, the ERD is presented in **two balanced modular diagrams** covering every entity and relationship in `Part 7.4`:

1. **ERD 1 — Center, Identity, People, Academic Structure & Attendance (`erd-01-people-academic`)**
2. **ERD 2 — Learning, Assessment, Finance, Communication, Audit & AI (`erd-02-assessment-finance-ai`)**

### Relationship Rules (`Part 7.4` & `Part 7.5`)
- **Single-Center Hook (`CenterId = 1`):** `Center` (`1`) relates to all center-scoped entities (`*`) via `CenterId` fixed to `1`. *(Omitted as repeating lines on every table in the diagrams below for visual clarity; enforced on every center-scoped table in [database-schema.md](database-schema.md).)*
- **Foreign Key Delete Behavior (`Part 7.4`, `Part 13.2`):** All foreign keys use **`DeleteBehavior.Restrict`** to prevent accidental cascade deletion of academic/financial history (`D-16`) and avoid SQL Server multiple-cascade-path errors.
- **No Free-Text Statuses (`Part 7.3`, `T1.4` Acceptance):** All `Status`, `Type`, `Method`, `Difficulty`, `Audience`, `Level`, and `Mode` columns map to `int`-backed C# enums in `DAL/Enums/`.

---

## 2. ERD 1 — Center, Identity, People, Academic & Attendance (`erd-01-people-academic`)

![ERD Part 1 — People and Academic Structure](diagrams/erd-01-people-academic.png)

- **Mermaid Source:** [erd-01-people-academic.mmd](diagrams/erd-01-people-academic.mmd)
- **Vector SVG:** [erd-01-people-academic.svg](diagrams/erd-01-people-academic.svg)

### Covered Entities & Cardinalities
- `Center` (`1`) ──< center-scoped tables (`*`)
- `ApplicationUser` (`1`) ── (`0..1`) `Student`, `Teacher`, `Assistant`, `Parent` *(Identity user linkage)*
- `Parent` (`*`) ── (`*`) `Student` via **`ParentStudent`** *(unique `(ParentId, StudentId)` + `Relationship`)*
- `Course` (`1`) ──< `Group` (`*`) >── (`1`) `Teacher`
- `Group` (`1`) ──< `GroupSchedule` (`*`) >── (`1`) `Room` & (`1`) `AcademicTerm`
- `GroupSchedule` (`1`) ──< `Session` (`*`) *(nullable FK for ad-hoc/makeup sessions)*
- `Room` (`1`) ──< `Session` (`*`)
- `Session` (`0..1`) ──< `Session` (`*`) *(makeup session linked to cancelled original session, Part 4.7)*
- `Student` (`*`) ── (`*`) `Group` via **`Enrollment`**
- `Group` (`1`) ──< `WaitlistEntry` (`*`) >── (`1`) `Student`
- `Session` (`1`) ──< `Attendance` (`*`) >── (`1`) `Student` *(unique `(StudentId, SessionId)`, `BR-03`)*
- `RegistrationRequest` *(reviewed by `ApplicationUser`)*

---

## 3. ERD 2 — Learning, Assessment, Finance, Communication, Audit & AI (`erd-02-assessment-finance-ai`)

![ERD Part 2 — Learning, Assessment, Finance, Communication & AI](diagrams/erd-02-assessment-finance-ai.png)

- **Mermaid Source:** [erd-02-assessment-finance-ai.mmd](diagrams/erd-02-assessment-finance-ai.mmd)
- **Vector SVG:** [erd-02-assessment-finance-ai.svg](diagrams/erd-02-assessment-finance-ai.svg)

### Covered Entities & Cardinalities
- **Learning:** `Group` (`1`) ──< `Lecture` (`*`); `Group` (`1`) ──< `Assignment` (`*`) ──< `AssignmentSubmission` (`*`) >── (`1`) `Student`
- **Assessment & Gradebook:**
  - `Course` (`1`) ──< `Topic` (`*`) ──< `Question` (`*`) ──< `QuestionOption` (`*`) *(created by `Teacher`)*
  - `Group` (`1`) ──< `Quiz` (`*`)
  - `Quiz` (`*`) ── (`*`) `Question` via **`QuizQuestion`** (`Order`, `PointsOverride`)
  - `Quiz` (`1`) ──< `QuizAttempt` (`*`) >── (`1`) `Student` *(unique `(QuizId, StudentId, AttemptNumber)`)*
  - `QuizAttempt` (`1`) ──< `AttemptAnswer` (`*`) >── (`1`) `Question` *(and optional `QuestionOption`)*
  - `Student` (`1`) ──< `Grade` (`*`) >── (`1`) `Group` *(manual grades; Gradebook aggregates Assignments + Quizzes + `Grade`)*
- **Finance:**
  - `SubscriptionPlan` (`1`) ──< `Subscription` (`*`) >── (`1`) `Student` & (`1`) `Group`
  - `Subscription` (`1`) ──< `Installment` (`*`)
  - `Subscription` (`1`) ──< `Payment` (`*`) *(optional FK to `Installment`)*
  - `Teacher` (`1`) ──< `TeacherPayRule` (`*`) >── (`0..1`) `Group`
  - `Expense` *(created by `ApplicationUser`)*
- **Communication, Audit & AI:**
  - `ApplicationUser` (`1`) ──< `Notification` (`*`)
  - `Announcement` *(optional `GroupId`, optional `RoleName`, created by `ApplicationUser`)*
  - `Student` (`1`) ──< `StudentFeedback` (`*`) *(optional `TeacherId`, optional `GroupId`)*
  - `AuditLog` *(actor `ApplicationUser`)*
  - `Student` (`1`) ──< `StudentRiskSnapshot` (`*`)
  - `AiRequestLog` *(zero personal data, `BR-17`)*
