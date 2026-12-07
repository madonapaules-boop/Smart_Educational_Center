# User Acceptance Testing (UAT) Scripts — Per Role

> **Task:** `T3.4` — Testing and Quality Assurance  
> **Seeded Demo Password:** `Demo@12345` (`DbSeeder.DemoPassword`)  
> **Target Browsers:** Microsoft Edge & Google Chrome (Desktop `1280×800`, Tablet `768×1024`, Mobile `390×844`)  
> **Languages:** Arabic (`ar`, default RTL) and English (`en`, LTR)

---

## Preconditions
1. Start the web host (`dotnet run --project src/SmartCenter.Web`) or connect to the deployed staging URL.
2. Confirm `DbSeeder` has seeded the demo center, 2 terms, 3 courses, 4 groups, rooms, schedules, sessions, 6 students, 2 parents, 2 teachers, 1 assistant, quizzes, subscriptions, and payments.
3. Verify the default landing page (`/`) renders in **Arabic RTL** (`dir="rtl"`) with the center's name and zero student PII.

---

## UAT-01: Anonymous Visitor (`Visitor`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Browse public catalog | `/`, `/Home/Courses`, `/Home/Teachers`, `/Home/Schedule`, `/Home/Contact` | Center branding, active courses, active teachers, weekly schedule, and contact info render cleanly in RTL with zero student names, phones, codes, or emails. | `FR54`, `NFR3` |
| 2 | Switch language to English | Navbar language toggle (`POST /Culture/SetCulture`) | Page reloads with `<html lang="en" dir="ltr">`, English labels, and `.AspNetCore.Culture` cookie set. Switch back to Arabic (`RTL`). | `FR53`, `NFR6` |
| 3 | Submit registration request | `/Home/Register` | Submitting valid applicant details redirects with confirmation banner and creates a `Pending` `RegistrationRequest` without creating a login account yet. | `FR3`, `FR54` |
| 4 | Direct access to protected page | Navigate to `/Dashboard` or `/Students` | Redirects to `/Account/Login` (never leaks internal data). | `FR2`, `NFR2` |

---

## UAT-02: Center Owner / Admin (`admin@smartcenter.local`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Sign in & check KPIs | `/Account/Login` → `/Dashboard` | Lands on Admin dashboard showing active students, collected revenue, overdue count, at-risk count, and AI Mode badge (`Local`). | `FR1`, `FR41`, `FR48` |
| 2 | Center settings & logo upload | `/Settings` | Updating center name/currency persists across navbar/footer; uploading `.exe`/`.svg` logo is rejected with validation error; valid `.png`/`.jpg` succeeds. | `FR49`, `BR-15` |
| 3 | Review registration & manage users | `/RegistrationRequests`, `/Users` | Approving pending request generates reset link & sends email; deactivating a user prevents login (`BR-13`); Assistant permissions (`/Users/AssistantPermissions`) toggle cleanly; soft-deleted users can be restored. | `FR2`, `FR3`, `FR4`, `FR51` |
| 4 | Academic setup & scheduling | `/Terms`, `/Courses`, `/Rooms`, `/Groups` | Creating a group schedule auto-generates term sessions; overlapping room/teacher/student time slot is blocked with clear conflict message (`BR-02`); enrolling past group capacity places student on waitlist (`BR-01`). | `FR9`–`FR14` |
| 5 | Bulk student Excel import & QR ID card | `/Students/Import`, `/Students/QrCard/{id}` | Valid `.xlsx` rows import students; invalid rows report row-level errors; Student QR card renders scannable QR code and printable card. | `FR5`, `FR8` |
| 6 | Finance, expenses & teacher payout | `/Plans`, `/Subscriptions`, `/Payments/Record`, `/Expenses`, `/TeacherPayRules` | Discounted subscription computes non-negative `NetAmount`; offline payment prints valid PDF receipt (`IPdfService`); overpayment is blocked (`BR-08`); P&L and teacher payout totals match. | `FR29`–`FR32`, `FR34`, `FR35` |
| 7 | Reports, AI Insights, Audit & Backup | `/Reports`, `/AiInsights`, `/AuditLogs`, `/Backup` | PDF & Excel reports download cleanly; `Refresh All` computes explainable Risk Scores (`Local`); Audit Log shows grade/payment/delete trails; `Export` downloads ZIP excluding `PasswordHash`. | `FR42`, `FR44`, `FR50`, `FR52` |

---

## UAT-03: Teacher (`teacher1@smartcenter.local`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Sign in & scoped navigation | `/Dashboard`, `/Calendar` | Dashboard and weekly calendar show only Teacher 1's assigned groups and sessions (never Teacher 2's groups). | `FR15`, `FR41`, `BR-04` |
| 2 | Manual attendance & absent alert | `/Attendance/Take?sessionId=...` | Marking a student `Absent` saves attendance and dispatches in-app notification (`D-20`) to linked parent(s). | `FR16`, `FR19` |
| 3 | Upload lecture & AI summary | `/Lectures` | Uploading `.pdf` lecture succeeds and notifies enrolled students; clicking **Summarize (AI)** returns extractive summary & key terms offline (`Local`). | `FR20`, `FR45` |
| 4 | Assignment creation & grading | `/Assignments` | Creating assignment with deadline works; grading student submission records score, feedback, and writes `AuditLog` (`BR-16`). | `FR22`, `FR50` |
| 5 | Question bank, AI draft & quiz builder | `/Questions`, `/Quizzes`, `/AiInsights` | AI Question Generator produces draft MCQs (`IsAiGenerated`) for teacher review without auto-saving; published quiz with attempts locks structure (`BR-18`); written answers can be graded and exam analytics viewed. | `FR23`, `FR24`, `FR26`, `FR27`, `FR46` |
| 6 | Group announcement & gradebook | `/Announcements`, `/Gradebook` | Teacher can broadcast to own group only (center-wide option unavailable/blocked); unified gradebook updates student grades with concurrency check (`BR-10`). | `FR28`, `FR38` |
| 7 | Cross-teacher isolation check | Open `/Groups/Edit/{teacher2GroupId}` | Access denied (`403 Forbidden`) rendered cleanly without stack trace. | `BR-04`, `BR-07`, `NFR3` |

---

## UAT-04: Assistant (`assistant1@smartcenter.local`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Permission-gated dashboard & nav | `/Dashboard` | Sidebar shows only workflows enabled for Assistant 1 (`CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`, `CanManageSchedule`; `Reports` hidden if unchecked). | `FR2`, `FR41`, `BR-14` |
| 2 | QR & manual attendance check-in | `/Attendance/Take` | Scanning or submitting student QR token marks `Present` idempotently (`FR17`). | `FR16`, `FR17` |
| 3 | Offline fee collection & WhatsApp reminder | `/Subscriptions`, `/Payments/Record` | Recording cash payment updates balance and produces receipt PDF; overdue reminder displays `wa.me` link with normalized phone & prefilled message. | `FR31`, `FR32`, `FR39` |
| 4 | Permission denial check | Navigate to `/Users`, `/Settings`, `/Backup`, or `/Reports` (when disabled) | Returns `403 Forbidden` error page (`Error403`). | `FR2`, `BR-14` |

---

## UAT-05: Student (`student1@smartcenter.local`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Sign in, schedule & QR card | `/Dashboard`, `/Calendar`, `/Students/MyQrCard` | Sees only enrolled groups, attendance rate, upcoming quizzes, and personal downloadable QR ID card. | `FR5`, `FR15`, `FR18`, `FR41` |
| 2 | Enrolled lectures & assignments | `/Lectures`, `/Assignments` | Can open/download enrolled group lectures (`FR21`); submitting after due date sets `IsLate = true`; cannot access unenrolled group content (`403`). | `FR21`, `FR22`, `BR-04` |
| 3 | Timed quiz with autosave & submit | `/Quizzes/Take/{quizId}` | Countdown timer displays; selecting options triggers AJAX autosave; reloading resumes the same attempt; submitting auto-grades objective questions immediately. | `FR25`, `FR26`, `FR27`, `BR-05` |
| 4 | Grades, AI study plan & survey | `/Gradebook`, `/AiInsights/StudyPlan`, `/Feedback` | Views combined gradebook; AI Study Plan orders weak topics first; submits 1–5 rating feedback for an enrolled group. | `FR28`, `FR40`, `FR47` |

---

## UAT-06: Parent (`parent1@smartcenter.local`)
| Step | Action | Route / Control | Expected Result | Traceability |
|---|---|---|---|---|
| 1 | Children list & progress view | `/Parent/Children`, `/Parent/Progress` | Shows only Parent 1's linked children (e.g., `Student 1`, `Student 2`) with attendance, assignments, quiz scores, and teacher notes. | `FR6`, `FR41`, `FR43` |
| 2 | Download Student Progress PDF | `/Reports/StudentProgressPdf?studentId=...` | Downloads formatted Arabic/English PDF progress report for linked child. | `FR43` |
| 3 | Online payment via Mock gateway | `/Parent/Dues` → **Pay Online** → Mock Checkout | Redirects to `/PaymentWebhook/MockCheckout`, completes simulated payment via HMAC-signed webhook, updates installment/paid total, and shows new receipt in `/Parent/Receipts`. | `FR33`, `FR36`, `BR-11` |
| 4 | Cross-parent isolation check | Attempt `/Parent/Progress?studentId={student3Id}` or `/Parent/Receipt/{otherId}` | Strictly blocked with `403 Forbidden`. | `BR-04`, `BR-07`, `NFR3` |

---

## UAT-07: Cross-Browser RTL/LTR & Responsive Sign-Off Checklist
- [x] Verified RTL (`ar`) and LTR (`en`) switching via `/Culture/SetCulture` sets `.AspNetCore.Culture` cookie and flips `<html dir="rtl|ltr">`.
- [ ] Manual browser walkthrough on Edge & Chrome at `1280×800`, `768×1024`, and `390×844` recommended before live classroom presentation (`T3.5`).
