# AI Layer Design — Smart Educational Center Management Platform

> **Task:** `T1.4` — Architecture and Database Design  
> **Authoritative Sources:** `SMART_CENTER_PROJECT_CONTEXT.md` (Parts 1.8, 3.2 `D-05`/`D-06`, 4.8 `BR-17`, 4.9, 5.6, 6.1–6.3, 7.2, 9 `FR44`–`FR48`/`NFR9`), `docs/03-requirements/use-cases.md` (`UC-17`, `UC-18`), `docs/04-analysis/diagrams/seq-06-risk-score.mmd`

---

## 1. Design Principles & Safety Guarantees (`D-05`, `D-06`, `BR-17`, `NFR9`)

1. **Offline-First Default (`Local` Mode):** Works 100% locally with **zero API key and zero internet connection**. Presented honestly in UI and demos as an **"AI prototype that works offline"** (`D-06`).
2. **Optional `Advanced` Mode:** Uses an external LLM (e.g., Gemini free-tier API) behind the same `IAiService` interface, **off by default** (`AI:Mode = Local`), enabled only via configuration (`AI:ApiKey`).
3. **Zero Student PII Rule (`BR-17`, `NFR9`):** Student names, phones, emails, addresses, and parent details are **never** transmitted to any external API. External LLM calls receive only anonymized numeric/topic aggregates or teacher-provided lecture text.
4. **Graceful Fallback & Observability (`BR-17`):** Every call passes through `IAiService`. If `Advanced` mode has no key, times out, hits rate limits, or errors, it falls back automatically to `Local` mode and logs the execution (`Mode`, `Success`, `DurationMs`, sanitized `ErrorMessage`) in `AiRequestLog`.

![AI Layer Provider, PII Boundary and Fallback](diagrams/ai-01-provider-fallback.png)

- **Mermaid Source:** [ai-01-provider-fallback.mmd](diagrams/ai-01-provider-fallback.mmd)
- **Vector SVG:** [ai-01-provider-fallback.svg](diagrams/ai-01-provider-fallback.svg)

---

## 2. `IAiService` Contract & Provider Architecture (`Part 5.6`)

```csharp
public interface IAiService
{
    Task<RiskScoreResultDto> ComputeRiskAsync(int studentId, CancellationToken ct = default);
    Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default);
    Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(string text, int count, int topicId, CancellationToken ct = default);
    Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, CancellationToken ct = default);
}
```

### Configuration (`IOptions<AiOptions>` — `Part 5.6`, `Part 13.2`)
- `AI:Mode`: `Local` *(default)* | `Advanced`
- `AI:Provider`: `Gemini` *(used only when `AI:Mode == Advanced`)*
- `AI:ApiKey`: stored in `dotnet user-secrets` / host config panel (`Part 10.5`)
- `AI:RiskWeights`: configurable defaults `{ Attendance: 30, GradeTrend: 30, MissedAssignments: 20, OverduePayments: 20 }` and `{ AttendanceWindowSessions: 8 }` (`Part 6.1`)

### Provider Selection & Fallback Pattern
A scoped **`AiServiceCoordinator`** (implementing `IAiService`) aggregates anonymized inputs from `ApplicationDbContext` (`AsNoTracking`), delegates to `ILocalAiProvider` or `IAdvancedAiProvider` based on `AI:Mode` + presence of `AI:ApiKey`, catches provider failures to fall back to `ILocalAiProvider`, and writes an `AiRequestLog` entry (`Type`, `Mode`, `Success`, `DurationMs`, `ErrorMessage`, `CreatedAt` — zero PII).

---

## 3. Algorithms & Functional Specifications (`Part 6.1`)

### 3.1 Explainable Student Risk Score (`FR44`, `UC-17`, `Must`)
- **Output:** `StudentRiskSnapshot` (`StudentId`, `Score` `0..100` or `null`, `Level` [`Low < 35`, `Medium 35–64`, `High >= 65`], `ReasonsJson`, `ComputedAt` UTC, `Mode`).
- **Insufficient-Data Guard (`Part 6.1`, `UC-17` A1):** If a student lacks sufficient recorded academic/attendance history, return `"Not enough data"` (`Score = null`) rather than fabricating a misleading score. *(Exact minimum session/grade count threshold is tuned in `T3.3` via `AiOptions`.)*
- **Weighted Scoring Model (Default Weights Sum = `100`):**

| Factor | Default Weight | Measurement Definition (`Part 6.1`) | Example Reason String |
|---|---|---|---|
| **Attendance** | `30` | `(Absent + Late weight) / last N sessions` (`N = 8` default) | `"Absent in 4 of last 8 sessions"` |
| **Grade Trend** | `30` | Last `3` grades vs. previous `3` grades / term average, normalized | `"Average dropped 18% over last 3 quizzes"` |
| **Missed Assignments** | `20` | Past-deadline assignments with `NotSubmitted` / total past-deadline group assignments | `"Missed 2 of 4 past-deadline assignments"` |
| **Overdue Payments** | `20` | `Overdue amount / Subscription.NetAmount`, capped at `1.0` | `"Overdue balance exceeds 50% of subscription"` |

- **Notification Trigger (`Part 4.9`, `seq-06`):** When a student newly transitions into `RiskLevel.High`, the calling service queues an in-app `Notification` for `Admin` and the owning `Teacher`(s) of the student's active groups.
- **Optional Prototype (`Could`, `Part 3.3` / `6.1`):** An optional ML.NET logistic regression prototype on synthetic data may be explored in `T3.3` only if time permits, always labeled *"prototype on demo data"*.

### 3.2 Lecture Summarizer (`FR45`, `Should`)
- **Local Algorithm (`Part 6.1`):** Extractive Arabic/English summarizer:
  1. Split lecture text into sentences.
  2. Tokenize and filter stop-words (Arabic + English stop-word lists).
  3. Score sentences by keyword term frequency.
  4. Return top `K` sentences in original order plus extracted key terms list.
- **Advanced Mode:** Sends lecture text only (no student data) to Gemini to produce concise summary + key terms; falls back to Local on error.

### 3.3 Draft Question Generator (`FR46`, `UC-18`, `Should`)
- **Local Algorithm (`Part 6.1`):**
  1. Extract important sentences and key terms from teacher-pasted lecture text.
  2. Mask a key term in a sentence to generate a fill-in-the-blank **`MCQ`** draft with 3 distractors sampled from other extracted key terms.
  3. Generate **`TrueFalse`** drafts by preserving or negating factual sentences.
- **Mandatory Teacher Review (`BR-17` / `FR46`):** Drafts are returned as `DraftQuestionDto` (`IsAiGenerated = true`) in an editable review UI; **nothing is saved to `Questions` (`Question Bank`)** until the `Teacher` explicitly edits/approves and clicks Save.

### 3.4 Personalized Study Plan (`FR47`, `US-45`, `Could`)
- **Local Algorithm (`Part 6.1`):**
  1. Aggregate the signed-in `Student`'s accuracy per `Topic` across graded quizzes/assignments.
  2. Sort `Topic`s from **weakest to strongest**.
  3. Apply a deterministic template allocating suggested weekly review hours and focus reasons per weak topic.

---

## 4. AI UI Integration (`Part 6.3`)

- **Layout AI Mode Badge (`FR48`, `D-06`):** Persistent badge showing `AI Mode: Local` or `AI Mode: Advanced`.
- **AI Insights Page (`AiInsightsController`):** Accessible to `Admin` (center-wide) and `Teacher` (own `Group`s only, `BR-04`), displaying `StudentRiskSnapshot` rows sorted by `Score` descending with `RiskLevel` badges and human-readable reasons.
- **Module Action Hooks (`T3.3` partials integrated with `T2.3`/`T2.4`):**
  - Lecture view (`T2.3`): **Summarize** button (`SummarizeLectureAsync`)
  - Question Bank / Quiz Builder (`T2.4`): **Generate Questions** button (`GenerateQuestionsAsync`)
  - Student portal (`T3.3`): **My Study Plan** view (`BuildStudyPlanAsync`)
