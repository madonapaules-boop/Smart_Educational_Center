using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T3.3 | Owner: AI Module | Status: IN-PROGRESS
// What exists: Deterministic offline LocalAiProvider (D-05, D-06, Part 6.1):
//              - Explainable Risk Score (weights 30/30/20/20 + reasons + guard)
//              - Extractive Arabic/English Lecture Summarizer
//              - Key-term masking MCQ & True/False Question Generator
//              - Weak-topic Study Plan builder
// ═══════════════════════════════════════════════════════════════════════════
public partial class LocalAiProvider : ILocalAiProvider
{
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        // English stop words
        "the", "and", "for", "that", "this", "with", "from", "are", "was", "were", "have", "has",
        "had", "not", "but", "they", "their", "them", "been", "being", "into", "over", "under",
        "such", "only", "also", "more", "most", "some", "many", "very", "than", "then", "when",
        "where", "which", "while", "will", "would", "could", "should", "about", "between", "each",
        "other", "these", "those", "there", "here", "what", "used", "using", "uses", "make", "made",
        // Arabic stop words
        "في", "من", "على", "إلى", "الى", "عن", "مع", "هذا", "هذه", "ذلك", "تلك", "التي", "الذي",
        "الذين", "التى", "الذى", "كان", "كانت", "يكون", "تكون", "أن", "إن", "او", "أو", "ثم", "بل",
        "قد", "لقد", "ما", "لا", "لم", "لن", "هو", "هي", "هم", "نحن", "أنت", "كل", "بعض", "بين",
        "عند", "بعد", "قبل", "حيث", "كما", "أي", "اي", "حتى", "منذ", "خلال", "ضد", "نحو", "حول"
    };

    private readonly AiOptions _options;

    public LocalAiProvider(IOptions<AiOptions> options)
    {
        _options = options.Value;
    }

    public RiskScoreResultDto ComputeRisk(int studentId, StudentRiskMetricsInput metrics, DateTime utcNow)
    {
        // Insufficient-data guard (Part 6.1)
        if (metrics.AttendanceSessionsCount == 0
            && metrics.RecentGradesPercent.Count == 0
            && metrics.PastDeadlineAssignmentsCount == 0
            && metrics.TotalNetSubscriptionAmount <= 0m)
        {
            return new RiskScoreResultDto(
                studentId,
                null,
                null,
                ["Not enough data — record attendance, grades, or assignments first."],
                AiMode.Local,
                utcNow);
        }

        var reasons = new List<string>();
        double totalScore = 0;

        // 1. Attendance factor (default weight 30)
        if (metrics.AttendanceSessionsCount > 0)
        {
            var effectiveMissed = metrics.AbsentCount + (0.5 * metrics.LateCount);
            var ratio = Math.Clamp(effectiveMissed / metrics.AttendanceSessionsCount, 0.0, 1.0);
            var points = ratio * 30.0;
            totalScore += points;

            if (metrics.AbsentCount > 0 || metrics.LateCount > 0)
            {
                reasons.Add($"Absent in {metrics.AbsentCount} and late in {metrics.LateCount} of last {metrics.AttendanceSessionsCount} sessions.");
            }
        }

        // 2. Grade trend factor (default weight 30)
        if (metrics.RecentGradesPercent.Count > 0)
        {
            double gradeRisk = 0;
            var recent3 = metrics.RecentGradesPercent.TakeLast(3).ToList();
            var recentAvg = (double)recent3.Average();

            if (metrics.RecentGradesPercent.Count >= 4)
            {
                var previous = metrics.RecentGradesPercent
                    .Take(metrics.RecentGradesPercent.Count - 3)
                    .TakeLast(3)
                    .ToList();
                var prevAvg = (double)previous.Average();
                var drop = prevAvg - recentAvg;

                if (drop > 0)
                {
                    gradeRisk += Math.Clamp(drop / 40.0, 0.0, 1.0) * 18.0;
                    if (drop >= 5.0)
                    {
                        reasons.Add($"Grade average dropped by {Math.Round(drop, 1)}% over the last 3 assessments.");
                    }
                }

                if (recentAvg < 65.0)
                {
                    gradeRisk += Math.Clamp((65.0 - recentAvg) / 65.0, 0.0, 1.0) * 12.0;
                }
            }
            else if (recentAvg < 75.0)
            {
                gradeRisk = Math.Clamp((75.0 - recentAvg) / 75.0, 0.0, 1.0) * 30.0;
            }

            if (recentAvg < 60.0)
            {
                reasons.Add($"Recent assessment average is {Math.Round(recentAvg, 1)}% (below 60%).");
            }

            totalScore += Math.Clamp(gradeRisk, 0.0, 30.0);
        }

        // 3. Missed assignments factor (default weight 20)
        if (metrics.PastDeadlineAssignmentsCount > 0)
        {
            var missedRatio = Math.Clamp(
                (double)metrics.MissedAssignmentsCount / metrics.PastDeadlineAssignmentsCount,
                0.0,
                1.0);
            totalScore += missedRatio * 20.0;

            if (metrics.MissedAssignmentsCount > 0)
            {
                reasons.Add($"Missed {metrics.MissedAssignmentsCount} of {metrics.PastDeadlineAssignmentsCount} past-deadline assignments.");
            }
        }

        // 4. Overdue payments factor (default weight 20)
        if (metrics.TotalNetSubscriptionAmount > 0m && metrics.TotalOverdueAmount > 0m)
        {
            var overdueRatio = Math.Clamp(
                (double)(metrics.TotalOverdueAmount / metrics.TotalNetSubscriptionAmount),
                0.0,
                1.0);
            totalScore += overdueRatio * 20.0;
            reasons.Add($"Overdue balance is {Math.Round(overdueRatio * 100.0, 0)}% of net subscription.");
        }

        var score = Math.Clamp((int)Math.Round(totalScore, MidpointRounding.AwayFromZero), 0, 100);
        var level = score switch
        {
            >= 65 => RiskLevel.High,
            >= 35 => RiskLevel.Medium,
            _ => RiskLevel.Low
        };

        if (reasons.Count == 0)
        {
            reasons.Add("Attendance, grades, assignments, and payments are all in healthy standing.");
        }

        return new RiskScoreResultDto(studentId, score, level, reasons, AiMode.Local, utcNow);
    }

    public LectureSummaryDto SummarizeLecture(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new LectureSummaryDto("No lecture text provided to summarize.", Array.Empty<string>(), AiMode.Local);

        var sentences = SplitSentences(text);
        if (sentences.Count == 0)
            return new LectureSummaryDto(text.Trim(), Array.Empty<string>(), AiMode.Local);

        var freq = BuildWordFrequencies(text);
        var keyTerms = freq
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .Select(kv => kv.Key)
            .ToList();

        var topCount = Math.Min(4, Math.Max(1, (int)Math.Ceiling(sentences.Count * 0.4)));
        var topIndices = sentences
            .Select((sentence, idx) => new
            {
                Index = idx,
                Score = ScoreSentence(sentence, freq)
            })
            .OrderByDescending(x => x.Score)
            .Take(topCount)
            .Select(x => x.Index)
            .OrderBy(i => i)
            .ToList();

        var summary = string.Join(" ", topIndices.Select(i => sentences[i]));
        return new LectureSummaryDto(summary, keyTerms, AiMode.Local);
    }

    public IReadOnlyList<DraftQuestionDto> GenerateQuestions(string text, int count, int topicId)
    {
        if (string.IsNullOrWhiteSpace(text) || count <= 0)
            return Array.Empty<DraftQuestionDto>();

        var targetCount = Math.Clamp(count, 1, 15);
        var sentences = SplitSentences(text)
            .Where(s => ExtractTokens(s).Count >= 4)
            .ToList();

        if (sentences.Count == 0)
            return Array.Empty<DraftQuestionDto>();

        var freq = BuildWordFrequencies(text);
        var vocabulary = freq
            .OrderByDescending(kv => kv.Value)
            .Select(kv => kv.Key)
            .ToList();

        var fallbackDistractors = new[] { "Concept A", "Method B", "Principle C", "Factor D" };
        var drafts = new List<DraftQuestionDto>();

        for (var i = 0; i < sentences.Count && drafts.Count < targetCount; i++)
        {
            var sentence = sentences[i];
            var tokens = ExtractTokens(sentence)
                .Where(t => t.Length >= 4 && !StopWords.Contains(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(t => freq.GetValueOrDefault(t.ToLowerInvariant(), 1))
                .ToList();

            if (tokens.Count == 0)
                continue;

            // Alternate MCQ (key-term masking) and True/False drafts
            if (drafts.Count % 2 == 0)
            {
                var answer = tokens[0];
                var masked = MaskFirstOccurrence(sentence, answer);

                var distractors = vocabulary
                    .Where(w => !string.Equals(w, answer, StringComparison.OrdinalIgnoreCase))
                    .Take(3)
                    .ToList();

                foreach (var fb in fallbackDistractors)
                {
                    if (distractors.Count >= 3) break;
                    if (!string.Equals(fb, answer, StringComparison.OrdinalIgnoreCase))
                        distractors.Add(fb);
                }

                var options = new List<string>(4) { answer };
                options.AddRange(distractors.Take(3));

                // Deterministic rotation so correct option is not always index 0
                var correctIndex = drafts.Count % options.Count;
                if (correctIndex > 0)
                {
                    (options[0], options[correctIndex]) = (options[correctIndex], options[0]);
                }

                drafts.Add(new DraftQuestionDto(
                    topicId,
                    QuestionType.MCQ,
                    $"Fill in the blank: {masked}",
                    Difficulty.Medium,
                    options,
                    correctIndex));
            }
            else
            {
                drafts.Add(new DraftQuestionDto(
                    topicId,
                    QuestionType.TrueFalse,
                    $"True or False: {sentence}",
                    Difficulty.Easy,
                    ["True", "False"],
                    0));
            }
        }

        return drafts;
    }

    public StudyPlanDto BuildStudyPlan(int studentId, IReadOnlyList<TopicAccuracyInput> topics)
    {
        if (topics.Count == 0)
        {
            return new StudyPlanDto(
                studentId,
                [
                    new StudyPlanItemDto(
                        "General Review",
                        0m,
                        2,
                        "Complete at least one quiz or exam to generate topic-level study recommendations.")
                ],
                AiMode.Local);
        }

        var items = topics
            .OrderBy(t => t.AccuracyPercent)
            .ThenByDescending(t => t.AttemptsCount)
            .Select(t =>
            {
                var hours = t.AccuracyPercent switch
                {
                    < 50m => 4,
                    < 75m => 3,
                    _ => 1
                };

                var reason = t.AccuracyPercent switch
                {
                    < 50m => $"Priority focus: accuracy is {t.AccuracyPercent:0.#}% across {t.AttemptsCount} graded question(s). Review lecture notes and re-practice core examples.",
                    < 75m => $"Moderate focus: accuracy is {t.AccuracyPercent:0.#}% across {t.AttemptsCount} graded question(s). Solve targeted practice questions.",
                    _ => $"Maintenance review: strong accuracy ({t.AccuracyPercent:0.#}%) across {t.AttemptsCount} graded question(s)."
                };

                return new StudyPlanItemDto(t.TopicName, decimal.Round(t.AccuracyPercent, 1), hours, reason);
            })
            .ToList();

        return new StudyPlanDto(studentId, items, AiMode.Local);
    }

    private static List<string> SplitSentences(string text)
    {
        return SentenceSplitRegex()
            .Split(text.Trim())
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToList();
    }

    private static List<string> ExtractTokens(string text)
    {
        return WordTokenRegex()
            .Matches(text)
            .Select(m => m.Value)
            .ToList();
    }

    private static Dictionary<string, int> BuildWordFrequencies(string text)
    {
        var freq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in ExtractTokens(text))
        {
            var token = raw.ToLowerInvariant();
            if (token.Length < 3 || StopWords.Contains(token))
                continue;

            freq[token] = freq.GetValueOrDefault(token) + 1;
        }
        return freq;
    }

    private static double ScoreSentence(string sentence, Dictionary<string, int> freq)
    {
        var tokens = ExtractTokens(sentence)
            .Select(t => t.ToLowerInvariant())
            .Where(t => t.Length >= 3 && !StopWords.Contains(t))
            .ToList();

        if (tokens.Count == 0) return 0;
        var sum = tokens.Sum(t => freq.GetValueOrDefault(t, 0));
        return (double)sum / Math.Sqrt(tokens.Count);
    }

    private static string MaskFirstOccurrence(string sentence, string target)
    {
        var pattern = $@"\b{Regex.Escape(target)}\b";
        var replaced = Regex.Replace(sentence, pattern, "_____", RegexOptions.IgnoreCase);
        if (!string.Equals(replaced, sentence, StringComparison.Ordinal))
            return replaced;

        var idx = sentence.IndexOf(target, StringComparison.OrdinalIgnoreCase);
        return idx >= 0
            ? string.Concat(sentence.AsSpan(0, idx), "_____", sentence.AsSpan(idx + target.Length))
            : $"{sentence} (_____)";
    }

    [GeneratedRegex(@"(?<=[\.\!\?\n\r؟۔])\s+|\r?\n+")]
    private static partial Regex SentenceSplitRegex();

    [GeneratedRegex(@"[\p{L}\p{N}_-]+")]
    private static partial Regex WordTokenRegex();
}
