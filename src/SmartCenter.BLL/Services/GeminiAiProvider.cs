using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: Optional GeminiAiProvider (Advanced mode, off by default).
//              Enforces BR-17 / NFR9: zero student PII ever included in prompts.
//              Any missing key, HTTP error, or parse failure throws so AiService
//              falls back gracefully to LocalAiProvider.
// ═══════════════════════════════════════════════════════════════════════════
public class GeminiAiProvider : IAdvancedAiProvider
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AiOptions _options;

    public GeminiAiProvider(IHttpClientFactory httpClientFactory, IOptions<AiOptions> options)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
    }

    public async Task<RiskScoreResultDto> ComputeRiskAsync(
        int studentId,
        StudentRiskMetricsInput metrics,
        DateTime utcNow,
        CancellationToken ct = default)
    {
        // Zero PII: only anonymized numeric metrics are transmitted (BR-17, NFR9)
        var prompt =
            "Evaluate academic dropout risk (0-100) from anonymized metrics. " +
            "Return strict JSON: {\"score\": int, \"reasons\": [string]}. " +
            $"Metrics: attendanceSessions={metrics.AttendanceSessionsCount}, absent={metrics.AbsentCount}, " +
            $"late={metrics.LateCount}, recentGradesPercent=[{string.Join(",", metrics.RecentGradesPercent)}], " +
            $"pastDeadlineAssignments={metrics.PastDeadlineAssignmentsCount}, missedAssignments={metrics.MissedAssignmentsCount}, " +
            $"netAmount={metrics.TotalNetSubscriptionAmount:0.##}, overdueAmount={metrics.TotalOverdueAmount:0.##}.";

        var jsonText = await CallGeminiJsonAsync(prompt, ct);
        using var doc = JsonDocument.Parse(ExtractJsonObject(jsonText));
        var root = doc.RootElement;

        var score = Math.Clamp(root.GetProperty("score").GetInt32(), 0, 100);
        var reasons = root.TryGetProperty("reasons", out var reasonsEl) && reasonsEl.ValueKind == JsonValueKind.Array
            ? reasonsEl.EnumerateArray().Select(r => r.GetString() ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)).ToList()
            : new List<string> { "Computed by Advanced AI provider." };

        var level = score >= 65 ? RiskLevel.High : score >= 35 ? RiskLevel.Medium : RiskLevel.Low;
        return new RiskScoreResultDto(studentId, score, level, reasons, AiMode.Advanced, utcNow);
    }

    public async Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default)
    {
        var prompt =
            "Summarize the following lecture text concisely in its primary language and extract up to 6 key terms. " +
            "Return strict JSON: {\"summary\": string, \"keyTerms\": [string]}.\n\n" +
            text;

        var jsonText = await CallGeminiJsonAsync(prompt, ct);
        using var doc = JsonDocument.Parse(ExtractJsonObject(jsonText));
        var root = doc.RootElement;

        var summary = root.GetProperty("summary").GetString() ?? string.Empty;
        var keyTerms = root.TryGetProperty("keyTerms", out var ktEl) && ktEl.ValueKind == JsonValueKind.Array
            ? ktEl.EnumerateArray().Select(k => k.GetString() ?? string.Empty).Where(s => !string.IsNullOrWhiteSpace(s)).ToList()
            : new List<string>();

        return new LectureSummaryDto(summary, keyTerms, AiMode.Advanced);
    }

    public async Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(
        string text,
        int count,
        int topicId,
        CancellationToken ct = default)
    {
        var prompt =
            $"Generate {Math.Clamp(count, 1, 15)} draft MCQ questions with 4 options each from the lecture text below. " +
            "Return strict JSON array: [{\"text\": string, \"options\": [string,string,string,string], \"correctIndex\": int}].\n\n" +
            text;

        var jsonText = await CallGeminiJsonAsync(prompt, ct);
        using var doc = JsonDocument.Parse(ExtractJsonArray(jsonText));

        var list = new List<DraftQuestionDto>();
        foreach (var item in doc.RootElement.EnumerateArray())
        {
            var qText = item.GetProperty("text").GetString() ?? string.Empty;
            var opts = item.GetProperty("options").EnumerateArray().Select(o => o.GetString() ?? string.Empty).ToList();
            var correctIdx = Math.Clamp(item.GetProperty("correctIndex").GetInt32(), 0, Math.Max(0, opts.Count - 1));

            if (!string.IsNullOrWhiteSpace(qText) && opts.Count >= 2)
            {
                list.Add(new DraftQuestionDto(topicId, QuestionType.MCQ, qText, Difficulty.Medium, opts, correctIdx));
            }
        }

        return list;
    }

    public async Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, IReadOnlyList<TopicAccuracyInput> topics, CancellationToken ct = default)
    {
        // Zero PII: only topic names and accuracy percentages
        var topicsSummary = string.Join("; ", topics.Select(t => $"{t.TopicName}:{t.AccuracyPercent:0.#}%"));
        var prompt =
            "Build a prioritized weekly study plan from weakest to strongest topic. " +
            "Return strict JSON array: [{\"topicName\": string, \"accuracyPercent\": number, \"hours\": int, \"reason\": string}]. " +
            $"Topics: {topicsSummary}";

        var jsonText = await CallGeminiJsonAsync(prompt, ct);
        using var doc = JsonDocument.Parse(ExtractJsonArray(jsonText));

        var items = new List<StudyPlanItemDto>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            items.Add(new StudyPlanItemDto(
                el.GetProperty("topicName").GetString() ?? "Topic",
                el.GetProperty("accuracyPercent").GetDecimal(),
                Math.Clamp(el.GetProperty("hours").GetInt32(), 1, 10),
                el.GetProperty("reason").GetString() ?? string.Empty));
        }

        return new StudyPlanDto(studentId, items, AiMode.Advanced);
    }

    private async Task<string> CallGeminiJsonAsync(string prompt, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new InvalidOperationException("AI:ApiKey is not configured for Advanced mode.");

        var client = _httpClientFactory.CreateClient("GeminiAi");
        client.Timeout = TimeSpan.FromSeconds(20);

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash:generateContent?key={Uri.EscapeDataString(_options.ApiKey)}";
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    parts = new[] { new { text = prompt } }
                }
            }
        };

        using var response = await client.PostAsJsonAsync(url, payload, ct);
        response.EnsureSuccessStatusCode();

        using var body = await response.Content.ReadFromJsonAsync<JsonDocument>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Empty response from Gemini API.");

        var text = body.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString();

        if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Gemini API returned empty text.");

        return text;
    }

    private static string ExtractJsonObject(string raw)
    {
        var start = raw.IndexOf('{');
        var end = raw.LastIndexOf('}');
        return start >= 0 && end > start ? raw[start..(end + 1)] : raw;
    }

    private static string ExtractJsonArray(string raw)
    {
        var start = raw.IndexOf('[');
        var end = raw.LastIndexOf(']');
        return start >= 0 && end > start ? raw[start..(end + 1)] : raw;
    }
}
