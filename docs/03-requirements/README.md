# Requirements Documentation (`docs/03-requirements/`)

> **Task:** T1.2 — Requirements Gathering  
> **Phase:** Phase 1 — Plan and Design  
> **Track:** DEPI (Digital Egypt Pioneers Initiative) — Full Stack .NET  
> **Status:** Complete (Ready for handoff to T1.3, T1.4, and T3.4)  
> **Single Source of Truth:** Aligned with `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 1–9, 12–13)

---

## 1. Purpose

This directory contains the formal **Requirements Engineering package** for the **Smart Educational Center Management Platform** (a single-center ASP.NET Core MVC web application serving Egyptian tutoring centers). It bridges Phase 1 planning (`docs/01-planning/*`) with downstream **System Analysis (`T1.3`)**, **Architecture & Database Design (`T1.4`)**, and **QA & Testing (`T3.4`)**.

---

## 2. Deliverables Index

| Document | File | Summary |
|---|---|---|
| **Stakeholder Analysis** | [stakeholder-analysis.md](stakeholder-analysis.md) | Interest, influence, pain points, needs, constraints, and engagement strategy for Owner/Admin, Teachers, Assistants, Students, Parents, Visitors, and external/system actors |
| **User Stories** | [user-stories.md](user-stories.md) | **58 role-based user stories** (`US-01`–`US-58`) in `"As a <role>, I want … so that …"` format with testable acceptance criteria |
| **Use Cases** | [use-cases.md](use-cases.md) | **20 detailed textual use cases** (`UC-01`–`UC-20`) covering actors, preconditions, main flows, alternate/exception flows, postconditions, and business rules |
| **Requirements Specification** | [requirements-specification.md](requirements-specification.md) | Finalized **54 Functional Requirements** (`FR1`–`FR54`) prioritized with MoSCoW (`27 Must`, `18 Should`, `9 Could`) and **10 Non-Functional Requirements** (`NFR1`–`NFR10`) |
| **Traceability Matrix** | [traceability-matrix.md](traceability-matrix.md) | Complete end-to-end mapping: `FR/NFR → User Story → Use Case → Task Card → Verification Target` |

---

## 3. Handoff Notes for Downstream Tasks

- **To T1.3 (System Analysis & Behavior Models — `docs/04-analysis/*`):**
  - Use the actors in [stakeholder-analysis.md](stakeholder-analysis.md) (5 human roles + Visitor + Email Service, Payment Gateway, AI Provider) for the **Use Case Diagram**.
  - Use the 20 textual flows in [use-cases.md](use-cases.md) to derive DFDs (Context, Level 1, Level 2 Finance & Assessment), the 6 Sequence Diagrams, 3 Activity Diagrams, and 4 State Diagrams using exact Glossary terms and `Part 7.3` enum states.
- **To T1.4 (Architecture & Database Design — `docs/05-design/*`):**
  - Use [requirements-specification.md](requirements-specification.md) (`NFR1`–`NFR10` and Business Rules `BR-01`–`BR-18`) and the entity touchpoints across `UC-01`–`UC-20` to finalize the 3-tier architecture, shared interfaces (`Part 5.4`), ERD, physical schema, security policies, and `IAiService` design.
- **To T3.4 (Testing & Quality Assurance — `docs/08-testing/*`):**
  - Use [traceability-matrix.md](traceability-matrix.md) together with the acceptance criteria in [user-stories.md](user-stories.md) and alternate flows in [use-cases.md](use-cases.md) so every **Must** requirement (`27 FRs`) and critical **NFR** has at least one passing automated or documented manual test case.
