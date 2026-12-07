# User Manual — Smart Educational Center Management Platform

> **Task:** `T3.5` — Final Documentation and Delivery  
> **Languages:** Arabic (Default RTL) & English (LTR) — switchable from the top navbar (`EN` / `عربي`).  
> **Demo Password (Development):** `Demo@12345`

---

## 1. Getting Started & Signing In

1. Navigate to `/` (Public Website) or `/Account/Login`.
2. Switch language anytime via the top-right/top-left `EN` / `عربي` button (`POST /Culture/SetCulture`).
3. Sign in with any of the seeded role accounts (see [README.md](../../README.md#demo-accounts-development-only)) or submit a registration request at `/Home/Register`.

![Public & Authentication Wireframes](../06-ui-ux/mockups/wf-01-public-and-auth.svg)

---

## 2. Visitor (Anonymous Public Website)

- **Home (`/`):** Center overview, branding, quick links to courses, teachers, public schedule, and registration.
- **Courses (`/Home/Courses`):** Browse active courses and groups.
- **Teachers (`/Home/Teachers`):** View center instructors and specializations.
- **Schedule (`/Home/Schedule`):** Public weekly schedule overview.
- **Contact (`/Home/Contact`):** Center phone, email, and address.
- **Registration Request (`/Home/Register`):** Submit Full Name, Email, Phone, Requested Role (`Student`, `Parent`, `Teacher`), and Notes for Admin approval.

---

## 3. Admin / Owner (`admin@smartcenter.local`)

![Admin Dashboard RTL Mockup](../06-ui-ux/mockups/mockup-01-admin-dashboard-rtl.jpg)

1. **Dashboard (`/Dashboard`):** Center-wide KPIs (total students, today's sessions, attendance rate, monthly income, overdue total, high-risk students).
2. **Center Settings (`/Settings`):** Update center name, upload logo (`wwwroot/uploads/logos/`), choose primary/secondary brand colors, update contact info, and set currency label (default `EGP`).
3. **Users & Permissions (`/Users`):**
   - Activate/deactivate users (`BR-13`).
   - Soft-delete and restore users/students without losing academic/financial history (`D-16`).
   - Configure per-assistant permissions (`/Users/AssistantPermissions`) for `CanTakeAttendance`, `CanRecordPayments`, `CanViewStudents`, `CanManageSchedule`, and `CanViewReports`.
4. **Registration Requests (`/RegistrationRequests`):** Approve (assigning final role and sending password-set email) or Reject pending requests.
5. **People & Academic Setup:**
   - Manage `Students` (`/Students`, QR ID card `/Students/QrCard/{id}`, Excel import `/Students/Import`), `Parents` (`/Parents`, link/unlink children), `Teachers` (`/Teachers`), `Assistants` (`/Assistants`).
   - Manage `AcademicTerms` (`/AcademicTerms`), `Courses` (`/Courses`), `Rooms` (`/Rooms`), `Groups` (`/Groups`, capacity, waitlist, enrollments, weekly schedules with automatic session generation & conflict detection), `Sessions` (`/Sessions`, cancel/reschedule/makeup), and `Calendar` (`/Calendar`).
6. **Finance & Reports:**
   - Configure `Plans` (`/Plans`), `Subscriptions` (`/Subscriptions`, discounts, scholarships, installment schedules, `/Subscriptions/Overdue`), `Payments` (`/Payments`, record cash/transfer/wallet payments, download PDF receipt `/Payments/Receipt/{id}`), `Expenses` (`/Expenses`, profit/loss), and `TeacherPayRules` (`/TeacherPayRules`, `/TeacherPayRules/PayoutReport`).
   - Export Financial, Attendance, and Performance reports as **PDF** or **Excel** (`/Reports`).
7. **AI Insights, Communication & Governance:**
   - Monitor at-risk students with explainable reasons (`/AiInsights`).
   - Broadcast `Announcements` (`/Announcements/Create` to Center, Role, or Group).
   - Inspect immutable `AuditLogs` (`/AuditLogs`) and export database backup JSON (`/Backup`).

---

## 4. Teacher (`teacher1@smartcenter.local`, `teacher2@smartcenter.local`)

*Teachers see and manage **only their own groups** (`BR-04`).*

1. **Dashboard (`/Dashboard`):** Today's sessions, pending assignment grading, at-risk students in own groups, recent quiz analytics.
2. **Attendance (`/Attendance`):** Mark session attendance (`Present`, `Absent`, `Late`, `Excused`) or launch browser-camera QR check-in (`/Attendance/QrScanner`). Marking `Absent` automatically notifies linked parents.
3. **Lectures (`/Lectures`):** Upload lecture files or external video links (Zoom/Meet/YouTube/Drive) and click **Summarize with AI** to generate an extractive or LLM summary + key terms.
4. **Assignments (`/Assignments`):** Create assignments with deadlines, review student submissions (flagged `IsLate` if submitted after deadline), and enter scores + feedback.
5. **Question Bank & Quizzes (`/Questions`, `/Quizzes`):**
   - Build `Topic`-tagged questions (`MCQ`, `TrueFalse`, `Written`) or generate draft questions from lecture text (`/AiInsights/GenerateQuestions`) and review before saving.
   - Create timed `Quiz` / `Exam` assessments, publish, grade `Written` answers (`/Quizzes/Grade`), inspect hardest questions & distribution (`/Quizzes/Analytics`), and review `/Gradebook`.

---

## 5. Assistant (`assistant1@smartcenter.local`)

*Assistants see only modules enabled by the Admin (`BR-14`).*

1. **QR Check-In (`/Attendance/QrScanner`):** Scan student QR ID cards using the browser camera (or enter student code manually) to mark `Present` once per session (`BR-03`).
2. **Student Search (`/Students`):** Look up student profiles and enrollment status (if `CanViewStudents` is enabled).
3. **Fee Collection (`/Payments`, `/Subscriptions/Overdue`):** Record cash/transfer/wallet payments and print PDF receipts (if `CanRecordPayments` is enabled).

---

## 6. Student (`student1@smartcenter.local` … `student4@smartcenter.local`)

![Student Quiz Player RTL Mockup](../06-ui-ux/mockups/mockup-02-student-quiz-player-rtl.jpg)

1. **Dashboard (`/Dashboard`) & Calendar (`/Calendar`):** View personal weekly schedule and upcoming deadlines.
2. **My QR ID Card (`/Students/MyQrCard`):** Display or print personal QR code for door check-in.
3. **Lectures & Assignments (`/Lectures`, `/Assignments`):** Access materials for enrolled groups only; submit text or file assignments.
4. **Online Quizzes (`/Quizzes`):** Start available quizzes within the availability window. Answers autosave automatically (`POST /Quizzes/Autosave`), and the server-enforced countdown auto-submits on timeout (`BR-05`). Objective questions grade immediately.
5. **Grades, Study Plan & Feedback (`/Gradebook`, `/AiInsights/StudyPlan`, `/Feedback`):** Review grades, view personalized weak-topic study plan, and submit course feedback (1–5 rating).

---

## 7. Parent (`parent1@smartcenter.local`, `parent2@smartcenter.local`)

![Parent Portal & Mobile QR Mockup](../06-ui-ux/mockups/mockup-03-parent-portal-and-mobile-qr.jpg)
![Finance Payments & Receipts Mockup](../06-ui-ux/mockups/mockup-04-finance-payments-and-receipts.jpg)

*Parents have **read-only** academic access and online payment capabilities strictly for their linked children (`BR-04`, `NFR3`).*

1. **My Children (`/Parent/Children`):** Overview cards showing each linked child's attendance rate, recent quiz average, and remaining balance.
2. **Child Progress (`/Parent/Progress`):** Detailed recent attendance history, assignment/quiz/manual grades, and downloadable **Student Progress Report PDF** (`/Reports/StudentProgress/{studentId}`).
3. **Dues & Online Payment (`/Parent/Dues`):** View upcoming/overdue installments, open a prefilled WhatsApp inquiry link (`wa.me`), or click **Pay Online** to pay via **Paymob Sandbox** or the built-in **Mock Sandbox** (`MockCheckout`).
4. **Receipts (`/Parent/Receipts`):** Download official PDF receipts (`/Parent/Receipt/{paymentId}`).
