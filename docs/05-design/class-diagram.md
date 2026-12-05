# Class Diagrams — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 5.3, 5.4, 5.6, 7.1–7.4, 8, 13.1)

---

## 1. Purpose

The class diagrams model the static object-oriented structure across the **3-tier architecture**:
1. **BLL Shared Contracts & Core Services (`cls-01-bll-contracts`):** The 9 shared cross-task interfaces (`Part 5.4`), key domain services (`EnrollmentService`, `AttendanceService`, `QuizAttemptService`, `PaymentService`, `AiInsightsService`), thin MVC controller dependencies, and `ServiceResult<T>` / `PagedResult<T>`.
2. **DAL Domain Entities & Enums (`cls-02-domain-entities`):** Baseline entities (`Part 7.1`), Appendix C new entities (`Part 7.2`), navigation associations (`Part 7.4`), and the `Part 7.3` `Enums` catalog.

> **Baseline Reminder (`Part 5.1`):** Baseline entity class names in `src/` are final and must not be renamed. Confirm exact baseline property names in `src/` before `T2.1` creates the migration.

---

## 2. Class Diagram 1 — BLL Shared Contracts, Core Services & Layer Boundaries (`cls-01-bll-contracts`)

![BLL Contracts and Services Class Diagram](diagrams/cls-01-bll-contracts.png)

- **Mermaid Source:** [cls-01-bll-contracts.mmd](diagrams/cls-01-bll-contracts.mmd)
- **Vector SVG:** [cls-01-bll-contracts.svg](diagrams/cls-01-bll-contracts.svg)

### Key Architectural Highlights
- **Controller Isolation (`Part 13.1`):** Controllers (e.g., `EnrollmentsController`, `AttendanceController`, `QuizzesController`, `PaymentsController`, `AiInsightsController`) depend exclusively on BLL interfaces (`I*Service`, `IPdfService`, `IAiService`), DTOs, and ViewModels—never on `ApplicationDbContext` or DAL Entities.
- **Shared Cross-Task Contracts (`Part 5.4`):**
  - `ICurrentUserService` injects claims (`UserId`, `RoleName`, `StudentId?`, `ParentId?`, `TeacherId?`, `AssistantId?`) into BLL services so services never touch `HttpContext`.
  - `IOwnershipService` enforces `BR-04` and `BR-07` before any by-ID read or mutation.
  - `IAuditService` and `INotificationService` attach `AuditLog` and `Notification` entities to the shared scoped `ApplicationDbContext` without calling `SaveChangesAsync()`.
  - `IAiService` routes all AI requests (`ComputeRiskAsync`, `SummarizeLectureAsync`, `GenerateQuestionsAsync`, `BuildStudyPlanAsync`) through a provider selector (`Local` / `Advanced` with `Local` fallback).

---

## 3. Class Diagram 2 — DAL Domain Entities & Enum Relationships (`cls-02-domain-entities`)

![Domain Entities and Enums Class Diagram](diagrams/cls-02-domain-entities.png)

- **Mermaid Source:** [cls-02-domain-entities.mmd](diagrams/cls-02-domain-entities.mmd)
- **Vector SVG:** [cls-02-domain-entities.svg](diagrams/cls-02-domain-entities.svg)

### Domain Grouping Summary
- **Identity, Center & People:** `Center` (`CenterId = 1`), `ApplicationUser`, `Student`, `Parent`, `ParentStudent`, `Teacher`, `Assistant`, `RegistrationRequest`.
- **Academic & Attendance:** `AcademicTerm`, `Course`, `Room`, `Group`, `GroupSchedule`, `Session`, `Enrollment`, `WaitlistEntry`, `Attendance`.
- **Learning & Assessment:** `Lecture`, `Assignment`, `AssignmentSubmission`, `Topic`, `Question`, `QuestionOption`, `Quiz`, `QuizQuestion`, `QuizAttempt`, `AttemptAnswer`, `Grade`.
- **Finance:** `SubscriptionPlan`, `Subscription`, `Installment`, `Payment`, `Expense`, `TeacherPayRule`.
- **Communication, Governance & AI:** `Notification`, `Announcement`, `StudentFeedback`, `AuditLog`, `StudentRiskSnapshot`, `AiRequestLog`.
- **DAL Enums (`Part 7.3`):** `RoleName`, `AttendanceStatus`, `SessionStatus`, `EnrollmentStatus`, `WaitlistStatus`, `RegistrationStatus`, `SubmissionStatus`, `QuestionType`, `Difficulty`, `QuizType`, `QuizStatus`, `AttemptStatus`, `PaymentMethod`, `PaymentStatus`, `InstallmentStatus`, `SubscriptionStatus`, `NotificationType`, `AnnouncementAudience`, `RiskLevel`, `AiMode`, `AiRequestType`, `TeacherPayType`.
