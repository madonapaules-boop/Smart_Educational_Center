# Test Cases & Requirements Traceability — Smart Educational Center Platform

> **Task:** `T3.4` — Testing and Quality Assurance  
> **Acceptance Rule:** Every **Must (`M`)** requirement (`27/27`) has at least one passing automated test or documented UAT test case; all `FR1`–`FR54`, `NFR1`–`NFR10`, and `BR-01`–`BR-18` are traced below.

---

## 1. Functional Requirements Coverage (`FR1` – `FR54`)

| FR ID | Priority | Requirement Summary | Automated Test Coverage (`src/SmartCenter.Tests/`) | Manual UAT Case | Status |
|---|---|---|---|---|---|
| **FR1** | **M** | Login, logout, email password reset | `T3_4_IntegrationFlowTests.AllFiveRoles_CanSignIn_ViewDashboard_AndLogout`, `T3_4_SecurityTests.DeactivatedUser_RejectedAtLogin_AndRepeatedFailuresTriggerLockout` | `UAT-02 #1` | **Pass** |
| **FR2** | **M** | 5-role auth & configurable assistant permissions | `FoundationTests.OwnershipService_AssistantPermissionsAreEnforced`, `T2_2_PeopleAndAcademicTests.BR14_AssistantPermissions_...`, `T3_4_SecurityTests.Rbac_UnauthenticatedAndCrossRoleEndpoints_AreProperlyRestricted`, `T3_4_RemainingBllUnitTests.UserManagementService_...` | `UAT-02 #3`, `UAT-04 #1` | **Pass** |
| **FR3** | S | Public registration request & admin approve/reject | `T3_4_IntegrationFlowTests.PublicWebsite_BrowsingHasZeroPii_AndRegistrationApprovalFlow_WorksEndToEnd`, `T3_4_RemainingBllUnitTests.RegistrationRequestService_SubmitApproveReject_WorksWithAuditAndEmail` | `UAT-01 #3`, `UAT-02 #3` | **Pass** |
| **FR4** | **M** | Activate / deactivate users | `T3_4_RemainingBllUnitTests.UserManagementService_SetActive_SoftDelete_Restore_AndPermissions_WorkAndAudit`, `T3_4_SecurityTests.DeactivatedUser_RejectedAtLogin_AndRepeatedFailuresTriggerLockout` | `UAT-02 #3` | **Pass** |
| **FR5** | **M** | Manage students (CRUD, search, filter, photo, QR card) | `T2_2_PeopleAndAcademicTests.Acceptance_FullTermCanBeSetUpFromEmpty_...`, `T2_2_PeopleAndAcademicTests.Students_QrCardAndExcelImport_WorkEndToEnd`, `T3_4_PerformanceTests` (`/Students`) | `UAT-02 #5`, `UAT-05 #1` | **Pass** |
| **FR6** | **M** | Manage parents & link to students | `FoundationTests.OwnershipService_ParentCanOnlyAccessLinkedChildren`, `T3_4_RemainingBllUnitTests.ParentTeacherAssistantServices_CrudLinkingAndRoleIsolation_Work`, `T3_4_SecurityTests.ParentIsolation_...` | `UAT-06 #1` | **Pass** |
| **FR7** | **M** | Manage teachers and assistants | `T2_2_PeopleAndAcademicTests.Acceptance_FullTermCanBeSetUpFromEmpty_...`, `T3_4_RemainingBllUnitTests.ParentTeacherAssistantServices_CrudLinkingAndRoleIsolation_Work` | `UAT-02` | **Pass** |
| **FR8** | C | Import students from Excel | `T2_2_PeopleAndAcademicTests.Students_QrCardAndExcelImport_WorkEndToEnd` | `UAT-02 #5` | **Pass** |
| **FR9** | S | Academic years and terms | `T2_2_PeopleAndAcademicTests.Acceptance_FullTermCanBeSetUpFromEmpty_...`, `T3_4_RemainingBllUnitTests.AcademicStructureServices_TermCourseRoom_ValidationAndCurrentToggle_Work` | `UAT-02 #4` | **Pass** |
| **FR10** | **M** | Courses and groups (capacity, teacher, level) | `T2_2_PeopleAndAcademicTests.Acceptance_FullTermCanBeSetUpFromEmpty_...`, `T3_4_RemainingBllUnitTests.AcademicStructureServices_...` | `UAT-02 #4` | **Pass** |
| **FR11** | S | Rooms & teacher/room/student conflict detection | `T2_2_PeopleAndAcademicTests.BR02_ConflictChecker_DetectsTeacherRoomAndStudentOverlaps_AndIgnoresCancelled`, `T3_4_RemainingBllUnitTests.AcademicStructureServices_...` | `UAT-02 #4` | **Pass** |
| **FR12** | **M** | Weekly group schedule with auto-generated sessions | `T2_2_PeopleAndAcademicTests.Acceptance_FullTermCanBeSetUpFromEmpty_...` | `UAT-02 #4` | **Pass** |
| **FR13** | S | Cancel/reschedule/makeup session + notifications | `T2_2_PeopleAndAcademicTests.Sessions_CancelRescheduleMakeup_CallINotificationService`, `Sessions_MakeupConflictDetection_BlocksOverlappingRoomAndTeacher` | `UAT-02 #4` | **Pass** |
| **FR14** | **M** | Enroll student, waitlist when full, transfer groups | `T2_2_PeopleAndAcademicTests.BR01_CapacityWaitlistPromotionAndTransfer_EnforcedCorrectly` | `UAT-02 #4` | **Pass** |
| **FR15** | S | Weekly calendar per role | `T2_2_PeopleAndAcademicTests.BR04_RoleScopedIsolation_ForStudentParentTeacherAndAssistant` | `UAT-03 #1`, `UAT-05 #1` | **Pass** |
| **FR16** | **M** | Manual attendance (`Present`/`Absent`/`Late`/`Excused`) | `T2_3_AttendanceContentAssignmentTests.ManualAttendance_TriggersParentAlertOnAbsent_AndAuditsEdits_BR03_BR16_D20`, `T3_4_IntegrationFlowTests.AttendanceFlow_...` | `UAT-03 #2`, `UAT-04 #2` | **Pass** |
| **FR17** | S | QR check-in | `T2_3_AttendanceContentAssignmentTests.QrCheckIn_MarksPresentOnce_AndRejectsUnenrolled_BR03`, `T3_4_SecurityTests.AntiForgery_...` (`/Attendance/QrCheckIn`) | `UAT-04 #2` | **Pass** |
| **FR18** | **M** | Attendance history, rates, and absence report | `T2_3_AttendanceContentAssignmentTests.Attendance_EnforcesRoleAndPermissionIsolation_BR04_BR14`, `T3_2_DashboardsReportsPublicTests.Reports_ExportPdfAndExcel_...` | `UAT-05 #1` | **Pass** |
| **FR19** | **M** | Automatic parent notification on absence | `T2_3_AttendanceContentAssignmentTests.ManualAttendance_TriggersParentAlertOnAbsent_...`, `T3_4_IntegrationFlowTests.AttendanceFlow_TeacherMarksStudentAbsent_NotifiesParentInApp` | `UAT-03 #2` | **Pass** |
| **FR20** | **M** | Teacher uploads lectures (file or video link) | `T2_3_AttendanceContentAssignmentTests.Lectures_EnforceGroupVisibility_AndNotifyStudents_BR04`, `UploadHelper_ValidatesExtensionMimeSize_AndBlocksPathTraversal_BR15` | `UAT-03 #3` | **Pass** |
| **FR21** | **M** | Students see only enrolled groups' content | `T2_3_AttendanceContentAssignmentTests.Lectures_EnforceGroupVisibility_AndNotifyStudents_BR04`, `T3_4_SecurityTests.TeacherAndStudentGroupIsolation_BlocksCrossGroupAndSubmissionAccess` | `UAT-05 #2` | **Pass** |
| **FR22** | **M** | Assignments: deadline, submission, grading, late flag | `T2_3_AttendanceContentAssignmentTests.Assignments_Acceptance_StudentSubmits_TeacherGrades_StudentAndParentSeeResult_BR04_BR10_BR16` | `UAT-03 #4`, `UAT-05 #2` | **Pass** |
| **FR23** | **M** | Question bank with topics and difficulty | `T2_4_AssessmentEngineTests.QuestionBank_ValidatesOptions_EnforcesOwnership_AndSoftDeletes_BR04` | `UAT-03 #5` | **Pass** |
| **FR24** | **M** | Build quiz/exam (timer, shuffle, attempts, window) | `T2_4_AssessmentEngineTests.QuizBuilder_LocksStructureAfterPublishAndAttempts_BR18` | `UAT-03 #5` | **Pass** |
| **FR25** | **M** | Student takes timed quiz with autosave & auto-submit | `T2_4_AssessmentEngineTests.TimedQuiz_ReloadResumes_LateAutosaveTriggersAutoSubmitAndObjectiveAutoGrades_BR05_BR06_D19`, `T3_4_IntegrationFlowTests.QuizAttemptFlow_...` | `UAT-05 #3` | **Pass** |
| **FR26** | **M** | Auto-grade objective; manual grade written | `T2_4_AssessmentEngineTests.ObjectiveOnlyQuiz_AutoGradesToGraded_...`, `ManualWrittenGrading_AndExamAnalytics_...` | `UAT-03 #5`, `UAT-05 #3` | **Pass** |
| **FR27** | S | Result/answer review & exam analytics | `T2_4_AssessmentEngineTests.ManualWrittenGrading_AndExamAnalytics_EnforceConcurrencyAuditAndCalculateHardestQuestions_BR06_BR10_BR16` | `UAT-03 #5`, `UAT-05 #3` | **Pass** |
| **FR28** | **M** | Gradebook per group and per student | `T2_4_AssessmentEngineTests.Gradebook_CombinesAssignmentsQuizzesManualGrades_AndEnforcesOwnershipAndConcurrency_BR04_BR10_BR16` | `UAT-03 #6`, `UAT-05 #4` | **Pass** |
| **FR29** | **M** | Subscription plans, discounts, scholarships | `T2_5_FinanceCoreTests.Plans_And_Discounts_Enforce_BR09_NonNegativeNetAmount` | `UAT-02 #6` | **Pass** |
| **FR30** | S | Installment schedules | `T2_5_FinanceCoreTests.Payments_Installments_Refunds_OverpaymentGuard_And_RowVersion_StayConsistent` | `UAT-02 #6` | **Pass** |
| **FR31** | **M** | Record offline payments & print PDF receipt | `T2_5_FinanceCoreTests.Payments_Installments_Refunds_...`, `PdfService_Generates_Receipt_With_Ownership_Checks` | `UAT-02 #6`, `UAT-04 #3` | **Pass** |
| **FR32** | **M** | Paid, remaining, overdue amounts & reminders | `T2_5_FinanceCoreTests.Overdue_Evaluation_OnRequest_And_Reminder_Trigger_Work_BR12` | `UAT-02 #6`, `UAT-04 #3` | **Pass** |
| **FR33** | S | Online payment via gateway (sandbox/mock) | `T3_1_NotificationsParentPaymentTests.OnlinePaymentService_InvalidWebhookHmacRejected_AndReplayIsIdempotent`, `T3_4_IntegrationFlowTests.ParentPortal_OnlineMockPayment_...`, `T3_4_RemainingBllUnitTests.PaymentGateways_...` | `UAT-06 #3` | **Pass** |
| **FR34** | C | Center expenses & profit/loss summary | `T2_5_FinanceCoreTests.Expenses_ProfitLoss_And_TeacherPayRules_Compute_Accurately` | `UAT-02 #6` | **Pass** |
| **FR35** | C | Teacher revenue-share rules & payout report | `T2_5_FinanceCoreTests.Expenses_ProfitLoss_And_TeacherPayRules_Compute_Accurately` | `UAT-02 #6` | **Pass** |
| **FR36** | **M** | In-app notifications | `FoundationTests.AuditAndNotification_StageWithoutSaving_UntilCallerSaves`, `T3_4_RemainingBllUnitTests.NotificationService_InboxUnreadMarkReadAndDirectEmailFallback_Work`, `T3_4_IntegrationFlowTests.AttendanceFlow_...` | `UAT-03 #2` | **Pass** |
| **FR37** | S | Email notifications for key events | `T3_4_RemainingBllUnitTests.RegistrationRequestService_...`, `NotificationService_...`, `T3_4_IntegrationFlowTests.PublicWebsite_...` (`RecordingEmailSender`) | `UAT-02 #3` | **Pass** |
| **FR38** | S | Announcements to center, group, or role | `T3_1_NotificationsParentPaymentTests.AnnouncementService_TeacherCannotPostCenterWide_AndGroupBroadcastNotifiesStudents` | `UAT-03 #6` | **Pass** |
| **FR39** | C | One-click WhatsApp link with prefilled text | `T3_1_NotificationsParentPaymentTests.BuildWhatsAppLink_NormalizesEgyptianPhoneAndEncodesText` | `UAT-04 #3` | **Pass** |
| **FR40** | C | Student feedback survey | `T3_1_NotificationsParentPaymentTests.FeedbackService_EnrolledStudentCanSubmit_UnenrolledForbidden` | `UAT-05 #4` | **Pass** |
| **FR41** | **M** | Dashboard per role (5 roles) | `T3_2_DashboardsReportsPublicTests.Dashboards_AllFiveRoles_ReturnUsefulScopedData_AndEnforceRoleIsolation`, `T3_4_IntegrationFlowTests.AllFiveRoles_CanSignIn_ViewDashboard_AndLogout` | `UAT-02`–`UAT-06` | **Pass** |
| **FR42** | S | Export reports to PDF/Excel | `T3_2_DashboardsReportsPublicTests.Reports_ExportPdfAndExcel_ForFinancialAttendanceAndPerformance_AndEnforceScope` | `UAT-02 #7` | **Pass** |
| **FR43** | S | Student progress report PDF for parents | `T3_2_DashboardsReportsPublicTests.StudentProgressReportPdf_AllowsLinkedParent_AndBlocksUnlinkedParent_BR07`, `T3_4_IntegrationFlowTests.ParentPortal_OnlineMockPayment_...`, `T3_4_SecurityTests.ParentIsolation_...` | `UAT-06 #2` | **Pass** |
| **FR44** | **M** | Explainable Student Risk Score | `T3_3_AiModuleTests.LocalRiskScore_FlagsAtRiskWithReasons_AndRespectsInsufficientDataGuard`, `AiInsights_EnforcesRoleAndTeacherGroupScoping_BR04`, `T3_4_IntegrationFlowTests.AiAndAdminTools_...` | `UAT-02 #7` | **Pass** |
| **FR45** | S | Lecture summarizer | `T3_3_AiModuleTests.LectureSummarizer_QuestionGenerator_And_StudyPlan_WorkOfflineWithoutApiKey`, `T3_4_IntegrationFlowTests.AiAndAdminTools_...` | `UAT-03 #3` | **Pass** |
| **FR46** | S | Question generator with teacher review | `T3_3_AiModuleTests.LectureSummarizer_QuestionGenerator_And_StudyPlan_WorkOfflineWithoutApiKey` | `UAT-03 #5` | **Pass** |
| **FR47** | C | Personalized study plan from weak topics | `T3_3_AiModuleTests.LectureSummarizer_QuestionGenerator_And_StudyPlan_WorkOfflineWithoutApiKey`, `T3_4_IntegrationFlowTests.AiAndAdminTools_...` (`/AiInsights/StudyPlan`) | `UAT-05 #4` | **Pass** |
| **FR48** | C | AI mode switch (`Local` / `Advanced`) by config | `T3_3_AiModuleTests.AdvancedMode_FallsBackGracefullyToLocal_AndSendsZeroPii`, `FoundationTests.AiServiceStub_LogsRequestInLocalMode` | `UAT-02 #1` | **Pass** |
| **FR49** | **M** | Center settings (name, logo, colors, contact, currency) | `FoundationTests.CenterSettingsService_UpdatesSettingsAndLogsAudit`, `T3_4_SecurityTests.UploadValidation_...` (`/Settings`) | `UAT-02 #2` | **Pass** |
| **FR50** | S | Audit log for grades, payments, deletions | `FoundationTests.AuditAndNotification_...`, `T2_3`, `T2_4`, `T2_5`, `T3_4_RemainingBllUnitTests.AuditLogQueryService_...` | `UAT-02 #7` | **Pass** |
| **FR51** | C | Soft delete and restore | `T3_4_RemainingBllUnitTests.UserManagementService_SetActive_SoftDelete_Restore_AndPermissions_WorkAndAudit` | `UAT-02 #3` | **Pass** |
| **FR52** | C | Database backup export | `T3_2_DashboardsReportsPublicTests.BackupExport_AdminProducesZipExcludingPasswordHashes_AndLogsAudit_NonAdminForbidden`, `T3_4_IntegrationFlowTests.AiAndAdminTools_...` | `UAT-02 #7` | **Pass** |
| **FR53** | S | Arabic/English with RTL | `T3_4_IntegrationFlowTests.AiAndAdminTools_...` (`POST /Culture/SetCulture` sets `.AspNetCore.Culture` cookie) | `UAT-01 #2`, `UAT-07` | **Pass** |
| **FR54** | S | Public website (catalog, schedule, contact, register) | `T3_2_DashboardsReportsPublicTests.PublicSite_...`, `T3_4_IntegrationFlowTests.PublicWebsite_BrowsingHasZeroPii_AndRegistrationApprovalFlow_WorksEndToEnd` | `UAT-01 #1–#3` | **Pass** |

> **Must (`M`) Coverage Summary:** **27 / 27 (100%)** Must requirements have passing automated tests.

---

## 2. Non-Functional Requirements & Business Rules Verification

| ID | Attribute / Rule | Verification Evidence | Result |
|---|---|---|---|
| **NFR1** | Performance (`< 2s`) | `T3_4_PerformanceTests.HostEndpoints_RespondWithinNfr1Budget_UnderConcurrentRequests` (105 requests: p95 = `21.4 ms`, max = `29.2 ms`) | **Pass** |
| **NFR2** | Security (RBAC, lockout, CSRF, uploads) | `T3_4_SecurityTests` (6 tests covering RBAC, lockout after 5 failures, `.exe`/`.svg`/MIME/traversal blocking, anti-forgery `400`, webhook HMAC `401`) | **Pass** |
| **NFR3** | Privacy (minors, parent→child, teacher→group) | `T3_4_SecurityTests.ParentIsolation_...`, `TeacherAndStudentGroupIsolation_...`, `T3_4_IntegrationFlowTests.PublicWebsite_BrowsingHasZeroPii_...` | **Pass** |
| **NFR4** | Reliability (transactions, `RowVersion`, idempotency) | `T2_4_AssessmentEngineTests`, `T2_5_FinanceCoreTests`, `T3_1_NotificationsParentPaymentTests`, `T3_4_IntegrationFlowTests` | **Pass** |
| **NFR5** | Availability & Backup (shared host, on-request overdue) | `T2_5_FinanceCoreTests.Overdue_Evaluation_OnRequest_...`, `T3_2_DashboardsReportsPublicTests.BackupExport_...` | **Pass** |
| **NFR6** | Usability (RTL/LTR, responsive) | `T3_4_IntegrationFlowTests` culture cookie check + `UAT-07` | **Pass** |
| **NFR7** | Maintainability (3-tier DI, unit tests) | `dotnet build` (0 compile errors/code warnings) + full xUnit suite across all BLL services | **Pass** |
| **NFR8** | Auditability (`AuditLog`) | `FoundationTests`, `T2_3`, `T2_4`, `T2_5`, `T3_4_RemainingBllUnitTests.AuditLogQueryService_...` | **Pass** |
| **NFR9** | AI Safety (`Local` offline, zero PII) | `T3_3_AiModuleTests.LectureSummarizer_...`, `AdvancedMode_FallsBackGracefullyToLocal_AndSendsZeroPii` | **Pass** |
| **NFR10** | Extensibility (`CenterId = 1`) | `FoundationTests.SaveChanges_EnforcesCenterIdOne_OnCenterScopedEntities` | **Pass** |
| **BR-01..BR-18** | All 18 Binding Business Rules | Exercised across `T2_2`–`T3_4` test suites (see per-test annotations above) | **Pass** |
