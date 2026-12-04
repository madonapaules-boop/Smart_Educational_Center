# Project Proposal — Smart Educational Center Management Platform

> **Task:** T1.1 — Planning, Literature Review and Repository  
> **Track:** DEPI (Digital Egypt Pioneers Initiative) — Full Stack .NET  
> **Scope Note:** Academic graduation project with demo data. Phases are ordered with no fixed calendar dates.

---

## 1. Overview

**Smart Educational Center Management Platform** is an end-to-end web application designed to run a **single** private tutoring center in **one unified system**, replacing disconnected paper registers, Excel spreadsheets, fee notebooks, and WhatsApp groups.

> **"The complete operating system for the Egyptian tutoring center: management + teaching tools + parent follow-up + transparent AI early warning."**

Rather than a basic CRUD application, the platform integrates relational data modeling, server-enforced business rules, role- and record-based authorization (5 roles), a full academic learning loop, financial management with PDF receipts and sandbox online payments, multi-channel notifications, analytical reporting, and an offline-first explainable AI layer.

### 1.1 Target Audience
- **Primary:** Owners and administrators of small and medium tutoring centers in Egypt (Arabic-speaking, managing multiple teachers, groups, and hundreds of students).
- **Secondary:** Private teachers operating multiple student groups; small private academies/schools.
- **Future Evolution (Out of Current Scope):** Multi-center SaaS deployment. The data model retains `CenterId` fixed to `1` (`D-02`) so future multi-center expansion does not require a schema rebuild.

---

## 2. Problem Statement

Small and medium tutoring centers in Egypt commonly operate through fragmented manual workflows:
- **Attendance** is recorded on paper sheets at the door.
- **Grades and assessments** are tracked in isolated Excel files.
- **Tuition fees, installments, and teacher payouts** are logged in paper notebooks.
- **Parent communication** relies on manual phone calls or ad-hoc WhatsApp messages.

*(Note: These operational pain points represent domain assumptions to be validated with real centers; no production-scale claims are made.)*

This fragmentation creates severe operational and academic problems:
1. **Data loss and human error** across disconnected files and notebooks.
2. **Heavy administrative overhead**, especially at month-end when reconciling dues, overdue subscriptions, and teacher revenue shares.
3. **Lack of a single operational view** of center health, room/teacher schedule conflicts, or student progress.
4. **Delayed intervention:** teachers cannot easily spot struggling students early, center owners discover academic or financial issues too late, and parents—who fund and supervise the student—receive updates late or not at all.

**Before vs. After:**
- *Before:* The manager spends an entire day at month-end calculating dues and chasing paper attendance.
- *After:* Attendance, overdue balances, receipts, teacher payouts, and at-risk student flags are generated in seconds.

---

## 3. Objectives

1. **Unify Operations Across 5 Distinct Roles:** Deliver dedicated, authorization-enforced experiences for `Admin`, `Teacher`, `Assistant` (with configurable permissions), `Student`, and `Parent` (read-only monitoring plus online dues payment).
2. **Automate Academic Scheduling & Attendance:** Support `Academic Term`, `Course`, `Group`, `Room`, and `Group Schedule` management with automatic `Session` generation, server-side schedule conflict detection, waitlists, manual/QR attendance check-in, and automatic parent absence alerts.
3. **Close the Learning Loop (`Content → Assignment/Exam → Grading → Analysis`):** Enable lecture uploads, deadline-tracked `Assignment` submissions, a `Topic`-tagged `Question Bank`, timed online `Quiz / Exam` execution with autosave/auto-submit, objective auto-grading, written-answer manual grading, exam analytics, and a unified `Gradebook`.
4. **Streamline Center Finance:** Support `Subscription Plan` rules (monthly, per-term, per-session), discounts/scholarships, `Installment` tracking, cash/transfer/wallet/sandbox online `Payment` recording, PDF `Receipt` generation, overdue detection, center expenses, and teacher revenue-share payout reports.
5. **Provide Transparent, Offline-First AI Early Warning:** Implement `IAiService` with a default **Local** mode (no API key or internet required) that computes an explainable 0–100 `Risk Score` with human-readable reasons, alongside extractive lecture summarization, draft MCQ/True-False question generation, and weak-topic study plans—plus an optional **Advanced** LLM mode with zero student PII sent externally.
6. **Support Egyptian Context & Shared Hosting:** Deliver an Arabic-first (RTL) and English (LTR) responsive web interface built on ASP.NET Core MVC, EF Core, SQL Server, and Bootstrap 5, engineered for standard shared ASP.NET hosting.

---

## 4. Scope

### 4.1 In-Scope Core Modules (54 Functional Requirements across 11 Areas)
1. **Access & Security:** Login/logout, email password reset, 5-role authorization, configurable `Assistant` permissions, public registration request with admin approval, user activation/deactivation.
2. **People Management:** `Student` CRUD, search/filter, photo, QR ID card, Excel import (`Could`); `Parent` profiles linked to one or more students; `Teacher` and `Assistant` management.
3. **Academic Structure:** `Academic Term`, `Course`, `Group` (with capacity and waitlist), `Room`, `Group Schedule` with automatic `Session` generation, conflict detection (teacher/room/student), session cancel/reschedule/makeup, role-based weekly calendar.
4. **Attendance:** Manual and browser-camera QR check-in, attendance history/rates/absence report, automatic parent notification on `Absent`.
5. **Learning Content & Assignments:** `Lecture` resources (files or external video links) scoped to enrolled groups; `Assignment` creation, student file/text `Submission` with `IsLate` flag, teacher grading and feedback.
6. **Assessment Engine:** `Topic` and `Question Bank` (MCQ, True/False, Written), `Quiz / Exam` builder, timed online `Quiz Attempt` with server-enforced timer, autosave and auto-submit, objective auto-grading, manual written grading, answer review, exam analytics, `Gradebook`.
7. **Finance:** `Subscription Plan`, discounts/scholarships, `Subscription` and `Installment` schedules, `Payment` recording, PDF `Receipt`, remaining/overdue tracking, sandbox online payment (Paymob sandbox + Mock adapter with HMAC webhook verification), `Expense` profit/loss summary (`Could`), `TeacherPayRule` payout report (`Could`).
8. **Communication:** In-app `Notification`, email via SMTP (`MailKit`), `Announcement` broadcasts, one-click WhatsApp prefilled links (`wa.me`, `Could`), student feedback survey (`Could`).
9. **Reporting & Portals:** Role-specific dashboards, reports center with PDF/Excel export, parent student progress report PDF, public center website.
10. **AI Layer (`IAiService`):** Explainable `Risk Score` (`StudentRiskSnapshot`), lecture summarizer, draft question generator, personalized study plan (`Could`), `Local`/`Advanced` configuration switch (`Could`).
11. **System Administration:** `Center` settings (branding, currency), `AuditLog`, soft delete/restore (`Could`), database backup export (`Could`), Arabic/English RTL localization.

### 4.2 Working Decisions Summary
- **Single-center only (`D-01`, `D-02`):** `CenterId` remains fixed to `1`; no multi-tenant query filters or Platform Admin.
- **Technology stack (`D-04`, `D-10`):** ASP.NET Core MVC (3-tier: DAL / BLL / Web), EF Core, SQL Server, ASP.NET Identity, Bootstrap 5 RTL. Hosted on a regular ASP.NET shared host (no Docker, no CI/CD, no always-on worker).
- **Hybrid AI (`D-05`, `D-06`):** `Local` mode is default and offline; `Advanced` LLM mode is optional, off by default, and never receives student personal data.
- **Payments & Messaging (`D-07`, `D-08`):** Paymob sandbox + Mock payment adapter (no real money); in-app + SMTP + `wa.me` links (no official WhatsApp Business API).
- **Language & Localization (`D-11`, `D-12`):** Currency defaults to `EGP` (configurable); Arabic RTL default + English LTR via resource files.
- **Schema Governance (`D-15`):** Extending the existing single-center baseline (currently manual core CRUD without Quiz attempts, Assignment submissions, Parent role, Notifications, Finance receipts/online pay, AI, or Arabic/RTL); T2.1 creates the single Phase-2 migration for all new entities.

### 4.3 Out of Scope (Explicit Exclusions)
The following will **not** be built:
- Native mobile applications (web UI is responsive only).
- Built-in live video streaming (live classes link externally to Zoom/Meet/YouTube/Drive).
- Official WhatsApp Business API integration.
- Multi-center SaaS, marketplace, Platform Super Admin, or per-center domains.
- Production ML pipelines or custom deep-learning models (optional ML.NET prototype is `Could` and synthetic-data only).
- Real-money payment processing.
- Docker containers, automated CI/CD pipelines, or cloud-proprietary services.
- Hardware biometric attendance devices.

### 4.4 MoSCoW Prioritization Strategy
All features are prioritized as **Must (M)**, **Should (S)**, or **Could (C)** in `SMART_CENTER_PROJECT_CONTEXT.md` (Part 9). **Must** features are delivered first in Phase 2; if schedule pressure arises, **Could** items are dropped first, followed by **Should** items.
