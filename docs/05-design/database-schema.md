# Logical & Physical Database Schema — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Blocking Consumer:** **`T2.1`** *(creates all DAL entities, enums, `DbContext` configurations, and the single Phase-2 EF Core migration)*  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 4.7, 4.8, 5.1, 7.1–7.5, 10.4, 13.2)

---

## 1. Schema Governance & `T2.1` Migration Rules (`Part 5.1`, `Part 7.1`, `Part 10.4`)

1. **Extend Baseline, Never Rename (`D-15`):** `T2.1` must inspect `src/` first to confirm exact class/table/column names of the 15 baseline entities (`Part 7.1`). Existing names win and must not be renamed.
2. **Single Phase-2 Migration (`Part 10.4`):** Only `T2.1` creates the Phase-2 migration containing all `Part 7.1` field additions + all `Part 7.2` (Appendix C) entities, indexes, and constraints, merged first to `develop`.
3. **Global Type Conventions (`Part 7.2`, `Part 13.2`):**
   - Primary Keys: `int` (`IDENTITY(1,1)`) for domain entities *(verify `src/` baseline PK type; `ApplicationUser.Id` follows baseline Identity key type, typically `nvarchar(450)`)*.
   - Money: `decimal(18,2)` on all monetary amounts (`BR-08`).
   - Timestamps: `datetime2` stored exclusively in **UTC** (`D-17`). All new entities include `CreatedAt`; mutable entities include `UpdatedAt` (`Part 7.2`).
   - Enum Columns: Stored as `int` mapped to `DAL/Enums/*` (`Part 7.3`). **Zero free-text status strings.**
   - Concurrency Tokens: `rowversion` (`byte[]` with `[Timestamp]`) on `Payment`, `Grade`, `QuizAttempt`, and `AssignmentSubmission` (`Part 13.2`), plus `Subscription` recommended (`UC-13` / `seq-05` — confirm in `T2.1`).
   - Foreign Keys: `DeleteBehavior.Restrict` across all relationships (`Part 7.4`, `Part 13.2`).

---

## 2. `CenterId = 1` Strategy (`Part 7.5`, `D-01`, `D-02`, `NFR10`)

- `CenterId` (`int`, default `1`, FK → `Centers.CenterId`) is retained on center-scoped tables so future multi-center SaaS does not require a schema rebuild.
- **Assignment:** Set centrally in `ApplicationDbContext` (`SaveChangesAsync` override / base entity initializer) to `1`.
- **Forbidden:** Do **not** add EF Core global multi-tenant query filters, tenant resolution middleware, or Platform Admin entities.

---

## 3. Existing Baseline Entities & `T2.1` Additions (`Part 7.1`)

> **Important (`Part 5.1`):** `src/` is pending baseline import. The table below documents the baseline entities named in `Part 7.1` and the **exact extensions** `T2.1` adds to them. Confirm exact baseline table/column names in `src/` before running `dotnet ef migrations add`.

| Baseline Entity (`Part 7.1`) | Role in System | Exact `T2.1` Schema Extensions (`Part 7.1` & `Part 7.2`) |
|---|---|---|
| **`Center`** | Single center record (`CenterId = 1`) | Add settings fields (`FR49`): `LogoPath` (`nvarchar(500)`?), `PrimaryColor` (`nvarchar(20)`?), `SecondaryColor` (`nvarchar(20)`?), `ContactPhone`/`ContactEmail`/`Address`, `CurrencyLabel` (`nvarchar(20)`, default `'EGP'`). |
| **`ApplicationUser`** | ASP.NET Identity user (`Email` unique, `D-09`) | Ensure `IsActive` (`bool`, default `1`, `BR-13`), `IsDeleted` (`bool`, default `0`, `FR51`), `DeletedAt` (`datetime2`?). |
| **`Student`** | Learner profile (`UserId` FK → `ApplicationUser`) | Ensure `CenterId = 1`, `PhotoPath`?, `QrToken`/`StudentCode` (unique index for `FR5`/`UC-06`), `IsDeleted` (`bool`), `DeletedAt` (`datetime2`?). |
| **`Teacher`** | Instructor profile (`UserId` FK → `ApplicationUser`) | Ensure `CenterId = 1`, `IsActive` / `IsDeleted` (`FR51`/`US-08`). |
| **`Assistant`** | Front-desk staff (`UserId` FK → `ApplicationUser`) | Ensure `CenterId = 1`, per-assistant permission flags (`BR-14`: e.g., `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents` — stored on `Assistant` or dedicated permission columns/table; confirm baseline in `src/`). |
| **`Course`** | Subject catalog (`FR10`) | Ensure `CenterId = 1` retained. |
| **`Group`** | Class cohort (`CourseId`, `TeacherId`, `Capacity`, `Level`) | Ensure `CenterId = 1` retained; `Capacity > 0` (`BR-01`). |
| **`Session`** | Actual scheduled/makeup meeting (`GroupId`) | Add/ensure `GroupScheduleId` (`int?` FK), `RoomId` (`int?` FK), `Status` (`SessionStatus` enum), `IsMakeup` (`bool`, default `0`), `OriginalSessionId` (`int?` self-FK for makeup link, `Part 4.7`), `CenterId = 1` (`Part 5.1`). |
| **`Attendance`** | Attendance mark per `(StudentId, SessionId)` | Ensure `Status` (`AttendanceStatus` enum: `Present`, `Absent`, `Late`, `Excused`), `CheckedInAt` (`datetime2`?), unique index on `(StudentId, SessionId)` (`BR-03`), `CenterId = 1`. |
| **`SubscriptionPlan`** *(name may differ in `src/`)* | Tuition pricing rule (`FR29`) | Ensure `BillingMode` / `PlanType` (`Monthly`, `PerTerm`, `PerSession`), `Amount` (`decimal(18,2)`), `CenterId = 1`. |
| **`Subscription`** *(name may differ in `src/`)* | Student commitment to a `Group` (`Part 2`) | Add (`Part 7.2`): `GroupId` (if missing), `DiscountType` (`int?`), `DiscountValue` (`decimal(18,2)?`), `ScholarshipType` (`int?`), `ScholarshipValue` (`decimal(18,2)?`), `NetAmount` (`decimal(18,2)`), `Status` (`SubscriptionStatus` enum), `RowVersion` (`rowversion`, per `UC-13`/`seq-05`). |
| **`Payment`** | Financial transaction (`FR31`, `FR33`) | Add (`Part 7.2`): `InstallmentId` (`int?` FK), `Method` (`PaymentMethod` enum), `ProviderTransactionId` (`nvarchar(200)`?, unique filtered index), `ReceiptNumber` (`nvarchar(50)`?, unique filtered index), `Status` (`PaymentStatus` enum), `RowVersion` (`rowversion`, `Part 7.1`/`13.2`), `CenterId = 1`, `Amount` (`decimal(18,2)`). |
| **`Lecture`** | Group learning material (`FR20`) | Ensure `GroupId` FK, file path / external video URL (`D-13`), `CenterId = 1`. |
| **`Assignment`** | Group homework (`FR22`) | Ensure `GroupId` FK, `DueDate` (UTC `datetime2`), `MaxScore` (`decimal(18,2)`), `AllowResubmission` (`bool`, default `0`, `Part 4.7`). |
| **`Grade`** | Manual grade entries (`Part 2`, `Part 7.1`) | Add `RowVersion` (`rowversion`, `Part 7.1`/`13.2`), `UpdatedAt` (`datetime2`?). |
| **`Quiz`** | Timed assessment (`FR24`) | Add (`Part 7.2`): `GroupId` (`int` FK), `Type` (`QuizType` enum), `TotalPoints` (`decimal(18,2)`), `StartAt` (`datetime2`), `EndAt` (`datetime2`), `MaxAttempts` (`int`, default `1`), `ShuffleQuestions` (`bool`), `ShuffleOptions` (`bool`), `Status` (`QuizStatus` enum, default `Draft`). |

---

## 4. New Entities — Logical & Physical Tables (`Part 7.2` / Appendix C)

All tables below include `Id` (`int PK IDENTITY(1,1)`), `CreatedAt` (`datetime2 NOT NULL`), and `UpdatedAt` (`datetime2 NULL`) for mutable tables. Center-scoped tables carry `CenterId` (`int NOT NULL DEFAULT 1`).

### 4.1 People & Scheduling (`D1`–`D2`)

#### `Parents` (`Parent`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1`, FK → `Center` |
| `UserId` | `nvarchar(450)` | `NO` | FK → `ApplicationUser` (`Unique` index) |
| `FullName` | `nvarchar(150)` | `NO` | — |
| `Phone` | `nvarchar(30)` | `NO` | — |
| `Email` | `nvarchar(256)` | `NO` | Unique (`D-09`) |
| `Address` | `nvarchar(300)` | `YES` | — |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `ParentStudents` (`ParentStudent`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `ParentId` | `int` | `NO` | FK → `Parents` (`Restrict`) |
| `StudentId` | `int` | `NO` | FK → `Students` (`Restrict`) |
| `Relationship` | `nvarchar(50)` | `NO` | e.g., Father, Mother, Guardian |
| `CreatedAt` | `datetime2` | `NO` | UTC; **Unique Index** on `(ParentId, StudentId)` (`Part 7.4`) |

#### `Rooms` (`Room`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1`, FK → `Center` |
| `Name` | `nvarchar(100)` | `NO` | — |
| `Capacity` | `int` | `NO` | `> 0` |
| `IsActive` | `bit` | `NO` | Default `1` (`UC-03` A2) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `AcademicTerms` (`AcademicTerm`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1`, FK → `Center` |
| `Name` | `nvarchar(100)` | `NO` | — |
| `AcademicYear` | `nvarchar(20)` | `NO` | e.g., `2026-2027` |
| `StartDate` | `datetime2` | `NO` | UTC (`EndDate > StartDate`) |
| `EndDate` | `datetime2` | `NO` | UTC |
| `IsCurrent` | `bit` | `NO` | Default `0` |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `GroupSchedules` (`GroupSchedule`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1`, FK → `Center` |
| `GroupId` | `int` | `NO` | FK → `Groups` (`Restrict`) |
| `RoomId` | `int` | `NO` | FK → `Rooms` (`Restrict`) |
| `TermId` | `int` | `NO` | FK → `AcademicTerms` (`Restrict`) |
| `DayOfWeek` | `int` | `NO` | `System.DayOfWeek` (`0`–`6`) |
| `StartTime` | `time` | `NO` | Local Cairo slot time (`EndTime > StartTime`) |
| `EndTime` | `time` | `NO` | — |
| `IsActive` | `bit` | `NO` | Default `1` |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `Enrollments` (`Enrollment`) & `WaitlistEntries` (`WaitlistEntry`)
- *Note:* If `Enrollment` is already in `src/`, preserve its baseline name (`Part 5.1`); ensure `Status` uses `EnrollmentStatus` (`Active`, `Transferred`, `Dropped`, `Completed`).
- **`WaitlistEntries` (`WaitlistEntry`):** `Id` (`int PK`), `CenterId` (`int = 1`), `GroupId` (`int FK`), `StudentId` (`int FK`), `RequestedAt` (`datetime2`), `Status` (`int` → `WaitlistStatus`), `Position` (`int`), `CreatedAt` (`datetime2`), `UpdatedAt` (`datetime2`?). Index on `(GroupId, Status, Position)`.

#### `RegistrationRequests` (`RegistrationRequest`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `FullName` | `nvarchar(150)` | `NO` | — |
| `Email` | `nvarchar(256)` | `NO` | Unique check against `ApplicationUser` (`D-09`) |
| `Phone` | `nvarchar(30)` | `NO` | — |
| `RequestedRole` | `int` | `NO` | `RoleName` enum |
| `Notes` | `nvarchar(1000)` | `YES` | — |
| `Status` | `int` | `NO` | `RegistrationStatus` (`Pending`, `Approved`, `Rejected`), Indexed |
| `ReviewedBy` | `nvarchar(450)` | `YES` | FK → `ApplicationUser` |
| `ReviewedAt` | `datetime2` | `YES` | UTC |
| `CreatedAt` | `datetime2` | `NO` | UTC |

---

### 4.2 Learning & Assessment (`D3`–`D4`)

#### `AssignmentSubmissions` (`AssignmentSubmission`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `AssignmentId` | `int` | `NO` | FK → `Assignments` (`Restrict`) |
| `StudentId` | `int` | `NO` | FK → `Students` (`Restrict`) |
| `TextAnswer` | `nvarchar(max)` | `YES` | — |
| `FilePath` | `nvarchar(500)` | `YES` | Relative path under `wwwroot/uploads/submissions/` (`BR-15`) |
| `SubmittedAt` | `datetime2` | `YES` | UTC |
| `IsLate` | `bit` | `NO` | Default `0` (`SubmittedAt > Assignment.DueDate`, `D-18`) |
| `Status` | `int` | `NO` | `SubmissionStatus` (`NotSubmitted`, `Submitted`, `Graded`), Indexed |
| `Score` | `decimal(18,2)` | `YES` | Range `0..Assignment.MaxScore` |
| `Feedback` | `nvarchar(2000)` | `YES` | — |
| `GradedBy` | `nvarchar(450)` | `YES` | FK → `ApplicationUser` |
| `GradedAt` | `datetime2` | `YES` | UTC |
| `RowVersion` | `rowversion` | `NO` | Optimistic concurrency (`BR-10`, `Part 13.2`) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC; **Unique Index** on `(AssignmentId, StudentId)` |

#### `Topics` (`Topic`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `Name` | `nvarchar(150)` | `NO` | — |
| `CourseId` | `int` | `NO` | FK → `Courses` (`Restrict`) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `Questions` (`Question`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `TopicId` | `int` | `NO` | FK → `Topics` (`Restrict`) |
| `Type` | `int` | `NO` | `QuestionType` (`MCQ`, `TrueFalse`, `Written`) |
| `Text` | `nvarchar(max)` | `NO` | — |
| `Difficulty` | `int` | `NO` | `Difficulty` (`Easy`, `Medium`, `Hard`) |
| `Points` | `decimal(18,2)` | `NO` | Default points (`> 0`) |
| `CreatedByTeacherId` | `int` | `NO` | FK → `Teachers` (`Restrict`) |
| `IsAiGenerated` | `bit` | `NO` | Default `0` (`FR46`) |
| `IsDeleted` | `bit` | `NO` | Default `0` (`Part 7.2`) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `QuestionOptions` (`QuestionOption`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `QuestionId` | `int` | `NO` | FK → `Questions` (`Restrict`) |
| `Text` | `nvarchar(1000)` | `NO` | — |
| `IsCorrect` | `bit` | `NO` | Exactly 1 `true` for `MCQ`/`TrueFalse` (`US-28`) |
| `Order` | `int` | `NO` | Display order |
| `CreatedAt` | `datetime2` | `NO` | UTC |

#### `QuizQuestions` (`QuizQuestion`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `QuizId` | `int` | `NO` | FK → `Quizzes` (`Restrict`) |
| `QuestionId` | `int` | `NO` | FK → `Questions` (`Restrict`) |
| `Order` | `int` | `NO` | — |
| `PointsOverride` | `decimal(18,2)` | `YES` | Optional override of `Question.Points` |
| `CreatedAt` | `datetime2` | `NO` | UTC; **Unique Index** on `(QuizId, QuestionId)` |

#### `QuizAttempts` (`QuizAttempt`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `QuizId` | `int` | `NO` | FK → `Quizzes` (`Restrict`) |
| `StudentId` | `int` | `NO` | FK → `Students` (`Restrict`) |
| `StartedAt` | `datetime2` | `NO` | UTC (`BR-05` timer anchor) |
| `SubmittedAt` | `datetime2` | `YES` | UTC |
| `Status` | `int` | `NO` | `AttemptStatus` (`InProgress`, `Submitted`, `AutoSubmitted`, `Graded`), Indexed |
| `TotalScore` | `decimal(18,2)` | `YES` | Computed objective + manual score |
| `AttemptNumber` | `int` | `NO` | **Unique Index** on `(QuizId, StudentId, AttemptNumber)` (`Part 7.4`) |
| `RowVersion` | `rowversion` | `NO` | Optimistic concurrency (`BR-10`, `Part 13.2`) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `AttemptAnswers` (`AttemptAnswer`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `AttemptId` | `int` | `NO` | FK → `QuizAttempts` (`Restrict`) |
| `QuestionId` | `int` | `NO` | FK → `Questions` (`Restrict`) |
| `SelectedOptionId` | `int` | `YES` | FK → `QuestionOptions` (`Restrict`) |
| `TextAnswer` | `nvarchar(max)` | `YES` | For `Written` questions |
| `IsCorrect` | `bit` | `YES` | `null` while `Written` is pending manual grade (`BR-06`) |
| `AwardedPoints` | `decimal(18,2)` | `YES` | `null` indicates `PendingManualGrade` (`BR-06`) until graded |
| `Feedback` | `nvarchar(1000)` | `YES` | Teacher feedback |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC; **Unique Index** on `(AttemptId, QuestionId)` |

---

### 4.3 Finance (`D5`)

#### `Installments` (`Installment`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `SubscriptionId` | `int` | `NO` | FK → `Subscriptions` (`Restrict`) |
| `DueDate` | `datetime2` | `NO` | UTC |
| `Amount` | `decimal(18,2)` | `NO` | Sum of installments = `Subscription.NetAmount` |
| `PaidAmount` | `decimal(18,2)` | `NO` | Default `0.00` |
| `Status` | `int` | `NO` | `InstallmentStatus` (`Pending`, `PartiallyPaid`, `Paid`, `Overdue`), Indexed |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `Expenses` (`Expense`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `Category` | `nvarchar(100)` | `NO` | e.g., Rent, Utilities, Printing (`FR34`) |
| `Amount` | `decimal(18,2)` | `NO` | `> 0` |
| `Date` | `datetime2` | `NO` | UTC |
| `Notes` | `nvarchar(500)` | `YES` | — |
| `CreatedBy` | `nvarchar(450)` | `NO` | FK → `ApplicationUser` |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

#### `TeacherPayRules` (`TeacherPayRule`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `TeacherId` | `int` | `NO` | FK → `Teachers` (`Restrict`) |
| `Type` | `int` | `NO` | `TeacherPayType` (`Percentage`, `FixedPerSession`, `Monthly`) |
| `Value` | `decimal(18,2)` | `NO` | Percentage (`0..100`) or EGP amount |
| `GroupId` | `int` | `YES` | Optional FK → `Groups` (`Restrict`) |
| `CreatedAt` / `UpdatedAt` | `datetime2` | `NO` / `YES` | UTC |

---

### 4.4 Communication, Audit & AI (`D6`–`D8`)

#### `Notifications` (`Notification`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `UserId` | `nvarchar(450)` | `NO` | FK → `ApplicationUser` (`Restrict`), Indexed `(UserId, IsRead)` |
| `Title` | `nvarchar(200)` | `NO` | — |
| `Message` | `nvarchar(1000)` | `NO` | — |
| `LinkUrl` | `nvarchar(500)` | `YES` | — |
| `Type` | `int` | `NO` | `NotificationType` enum |
| `IsRead` | `bit` | `NO` | Default `0` |
| `EmailSent` | `bit` | `NO` | Default `0` |
| `CreatedAt` | `datetime2` | `NO` | UTC |

#### `Announcements` (`Announcement`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `Title` | `nvarchar(200)` | `NO` | — |
| `Body` | `nvarchar(max)` | `NO` | — |
| `Audience` | `int` | `NO` | `AnnouncementAudience` (`Center`, `Group`, `Role`) |
| `GroupId` | `int` | `YES` | Optional FK → `Groups` (`Restrict`) |
| `RoleName` | `int` | `YES` | Optional `RoleName` enum (`Part 7.3` — stored as enum int, not free string) |
| `CreatedBy` | `nvarchar(450)` | `NO` | FK → `ApplicationUser` |
| `CreatedAt` | `datetime2` | `NO` | UTC |

#### `StudentFeedbacks` (`StudentFeedback`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `StudentId` | `int` | `NO` | FK → `Students` (`Restrict`) |
| `TeacherId` | `int` | `YES` | Optional FK → `Teachers` (`Restrict`) |
| `GroupId` | `int` | `YES` | Optional FK → `Groups` (`Restrict`) |
| `Rating` | `int` | `NO` | `1..5` (`FR40`) |
| `Comment` | `nvarchar(1000)` | `YES` | — |
| `CreatedAt` | `datetime2` | `NO` | UTC |

#### `AuditLogs` (`AuditLog`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `UserId` | `nvarchar(450)` | `NO` | Actor `ApplicationUser.Id` |
| `Action` | `nvarchar(100)` | `NO` | e.g., `GradeUpdated`, `PaymentRecorded`, `RefundIssued`, `SoftDeleted` |
| `EntityName` | `nvarchar(100)` | `NO` | — |
| `EntityId` | `nvarchar(64)` | `NO` | String representation supports `int` & Identity `string` IDs |
| `OldValue` | `nvarchar(max)` | `YES` | JSON snapshot |
| `NewValue` | `nvarchar(max)` | `YES` | JSON snapshot |
| `Timestamp` | `datetime2` | `NO` | UTC, Indexed |
| `IpAddress` | `nvarchar(45)` | `YES` | IPv4/IPv6 |

#### `StudentRiskSnapshots` (`StudentRiskSnapshot`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `StudentId` | `int` | `NO` | FK → `Students` (`Restrict`), Indexed `(StudentId, ComputedAt)` |
| `Score` | `int` | `YES` | `0..100` (`null` when `"Not enough data"` per `UC-17` A1) |
| `Level` | `int` | `YES` | `RiskLevel` (`Low`, `Medium`, `High`) |
| `ReasonsJson` | `nvarchar(max)` | `NO` | JSON array of localized/human-readable reason strings |
| `ComputedAt` | `datetime2` | `NO` | UTC |
| `Mode` | `int` | `NO` | `AiMode` (`Local`, `Advanced`) |

#### `AiRequestLogs` (`AiRequestLog`)
| Column | SQL Type | Null | Constraints / Notes |
|---|---|---|---|
| `Id` | `int` | `NO` | PK (`IDENTITY`) |
| `CenterId` | `int` | `NO` | Default `1` |
| `Type` | `int` | `NO` | `AiRequestType` enum |
| `Mode` | `int` | `NO` | `AiMode` (`Local`, `Advanced`) |
| `Success` | `bit` | `NO` | — |
| `DurationMs` | `int` | `NO` | Execution latency |
| `ErrorMessage` | `nvarchar(1000)` | `YES` | Sanitized error/fallback note (**zero PII**, `BR-17`) |
| `CreatedAt` | `datetime2` | `NO` | UTC |

---

## 5. Complete DAL `Enums` Catalog (`Part 7.3`)

Every status and type below lives in `<Project>.DAL/Enums/`. Display names are localized via `.ar.resx` / `.en.resx` (`Part 10.1`). **No status is stored as a free string.**

| Enum Name (`Part 7.3`) | Defined Values (From Context Parts 4.7, 6.1, 7.2, 7.3) |
|---|---|
| `RoleName` | `Admin`, `Teacher`, `Assistant`, `Student`, `Parent` |
| `AttendanceStatus` | `Present`, `Absent`, `Late`, `Excused` |
| `SessionStatus` | `Scheduled`, `Held`, `Cancelled`, `Rescheduled` |
| `EnrollmentStatus` | `Active`, `Transferred`, `Dropped`, `Completed` |
| `WaitlistStatus` | `Waiting`, `Promoted`, `Cancelled` |
| `RegistrationStatus` | `Pending`, `Approved`, `Rejected` |
| `SubmissionStatus` | `NotSubmitted`, `Submitted`, `Graded` |
| `QuestionType` | `MCQ`, `TrueFalse`, `Written` |
| `Difficulty` | `Easy`, `Medium`, `Hard` |
| `QuizType` | `Quiz`, `Exam` |
| `QuizStatus` | `Draft`, `Published`, `Closed` |
| `AttemptStatus` | `InProgress`, `Submitted`, `AutoSubmitted`, `Graded` |
| `PaymentMethod` | `Cash`, `Transfer`, `Wallet`, `Online` |
| `PaymentStatus` | `Pending`, `Completed`, `Failed`, `Refunded` |
| `InstallmentStatus` | `Pending`, `PartiallyPaid`, `Paid`, `Overdue` |
| `SubscriptionStatus` | `Active`, `Paid`, `Overdue`, `Cancelled` |
| `NotificationType` | `Absence`, `Lecture`, `Assignment`, `SubmissionGraded`, `Quiz`, `Payment`, `Overdue`, `SessionChange`, `RiskAlert`, `Announcement`, `System` *(confirm exact members in `T2.1`)* |
| `AnnouncementAudience` | `Center`, `Group`, `Role` |
| `RiskLevel` | `Low`, `Medium`, `High` |
| `AiMode` | `Local`, `Advanced` |
| `AiRequestType` | `RiskScore`, `SummarizeLecture`, `GenerateQuestions`, `StudyPlan` *(derived from `Part 5.6` methods)* |
| `TeacherPayType` | `Percentage`, `FixedPerSession`, `Monthly` |
| *(Supporting Finance Enums from `Part 7.2`/`FR29`)* | `PlanBillingMode` (`Monthly`, `PerTerm`, `PerSession`), `DiscountType` (`Percentage`, `Fixed`) |

---

## 6. Required Indexes & Constraints (`Part 7.4`, `NFR1`, `NFR4`)

1. **Unique Indexes:**
   - `ApplicationUser.Email` (`NormalizedEmail` unique, `D-09`)
   - `ParentStudents(ParentId, StudentId)` (`Part 7.4`, `FR6`)
   - `Attendances(StudentId, SessionId)` (`Part 7.4`, `BR-03`)
   - `QuizAttempts(QuizId, StudentId, AttemptNumber)` (`Part 7.4`)
   - `AssignmentSubmissions(AssignmentId, StudentId)` (`BR-10` / `FR22`)
   - `QuizQuestions(QuizId, QuestionId)` (`FR24`)
   - `AttemptAnswers(AttemptId, QuestionId)` (`FR25`)
   - Filtered unique indexes (where non-null) on `Payment.ReceiptNumber` and `Payment.ProviderTransactionId` (`BR-11`)
   - Unique index on `Student.QrToken` / `StudentCode` (`FR5`, `UC-06`)
2. **Non-Unique Query Indexes (`Part 7.4`, `NFR1`):**
   - Index on **every foreign key** (`Part 7.4`)
   - Index on **every `Status` column** (`Session`, `Enrollment`, `WaitlistEntry`, `RegistrationRequest`, `AssignmentSubmission`, `Quiz`, `QuizAttempt`, `Subscription`, `Installment`, `Payment`)
   - Composite indexes for hot reads: `Notifications(UserId, IsRead, CreatedAt)`, `AuditLogs(EntityName, Timestamp)`, `StudentRiskSnapshots(StudentId, ComputedAt)`.

---

## 7. Normalization Notes

- **3NF Compliance:** Repeating group structures are decomposed (`Course → Topic → Question → QuestionOption`; `Subscription → Installment`; `Subscription → Payment`; `Quiz → QuizQuestion ← Question`; `Parent ↔ ParentStudent ↔ Student`).
- **Intentional Derived / Snapshot Columns (Domain-Required):**
  - `Subscription.NetAmount` (`BR-09`) preserves the agreed price after discount/scholarship even if plan base prices change later.
  - `Quiz.TotalPoints` caches sum of `QuizQuestion` points for locked published quizzes (`BR-18`).
  - `QuizAttempt.TotalScore` and `StudentRiskSnapshot` (`Score`, `Level`, `ReasonsJson`) store point-in-time evaluation snapshots for fast dashboards (`NFR1`) and auditability (`D-16`).
  - `AuditLog.OldValue` / `NewValue` store immutable JSON snapshots so history remains intact after edits or soft deletes (`BR-16`).

---

## 8. `DbSeeder` Blueprint (`Part 10.4` — Development Environment)

`T2.1` implements `DbSeeder` (Development only) seeding:
- `Center` (`CenterId = 1`, currency `EGP`, default colors)
- All 5 Identity roles (`Admin`, `Teacher`, `Assistant`, `Student`, `Parent`) + demo accounts for every role (demo passwords documented only in `README.md`, never in production seed)
- Multiple `Parent` accounts linked via `ParentStudent` to multiple `Student`s
- `2` `AcademicTerm`s, `Course`s, `Room`s, `Group`s, `GroupSchedule`s, `Session`s, `Enrollment`s
- `Attendance`, `Assignment`s/`AssignmentSubmission`s, `Topic`s/`Question`s/`Quiz`zes/`QuizAttempt`s, `SubscriptionPlan`s/`Subscription`s/`Installment`s/`Payment`s
- **Mix of good-standing and struggling students** (high absences, declining grades, missed assignments, overdue installments) so the `Local` AI `Risk Score` (`UC-17`) is immediately demonstrable.
