using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.BLL.Interfaces;
using SmartCenter.DAL.Data;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Working IAiService stub for Phase 2 callers; logs AiRequestLog with zero PII.
// What is left:// TODO(T3.3): replace stub with full Local + Advanced AI providers.
// ═══════════════════════════════════════════════════════════════════════════
public class AiServiceStub : IAiService
{
    private readonly ApplicationDbContext _db;
    private readonly IOptions<AiOptions> _options;
    private readonly ILogger<AiServiceStub> _logger;

    public AiServiceStub(
        ApplicationDbContext db,
        IOptions<AiOptions> options,
        ILogger<AiServiceStub> logger)
    {
        _db = db;
        _options = options;
        _logger = logger;
    }

    public async Task<RiskScoreResultDto> ComputeRiskAsync(int studentId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        await LogRequestAsync(AiRequestType.RiskScore, true, (int)sw.ElapsedMilliseconds, null, ct);

        return new RiskScoreResultDto(
            studentId,
            null,
            null,
            ["Not enough data (T2.1 AI stub — full Risk Score implemented in T3.3)"],
            AiMode.Local,
            DateTime.UtcNow);
    }

    public async Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var preview = string.IsNullOrWhiteSpace(text)
            ? string.Empty
            : (text.Length <= 200 ? text : text[..200] + "...");

        await LogRequestAsync(AiRequestType.SummarizeLecture, true, (int)sw.ElapsedMilliseconds, null, ct);
        return new LectureSummaryDto(preview, Array.Empty<string>(), AiMode.Local);
    }

    public async Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(string text, int count, int topicId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        await LogRequestAsync(AiRequestType.GenerateQuestions, true, (int)sw.ElapsedMilliseconds, null, ct);
        return Array.Empty<DraftQuestionDto>();
    }

    public async Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        await LogRequestAsync(AiRequestType.StudyPlan, true, (int)sw.ElapsedMilliseconds, null, ct);
        return new StudyPlanDto(studentId, Array.Empty<StudyPlanItemDto>(), AiMode.Local);
    }

    private async Task LogRequestAsync(AiRequestType type, bool success, int durationMs, string? error, CancellationToken ct)
    {
        _logger.LogInformation("AI stub executed {RequestType} in {Mode} mode", type, _options.Value.Mode);
        _db.AiRequestLogs.Add(new AiRequestLog
        {
            Type = type,
            Mode = AiMode.Local,
            Success = success,
            DurationMs = durationMs,
            ErrorMessage = error
        });
        await _db.SaveChangesAsync(ct);
    }
}

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 | Owner: Foundation | Status: DONE
// What exists: Safe logging IEmailSender stub so password reset & registration
//              flows work in T2.1 without SMTP credentials.
// What is left:// TODO(T3.1): replace with MailKit SMTP implementation.
// ═══════════════════════════════════════════════════════════════════════════
public class DevEmailSender : IEmailSender
{
    private readonly ILogger<DevEmailSender> _logger;

    public DevEmailSender(ILogger<DevEmailSender> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        // Never log tokens or body contents in production; only log recipient + subject at Information.
        _logger.LogInformation("DevEmailSender queued email to {Recipient} with subject {Subject}", toEmail, subject);
        return Task.CompletedTask;
    }
}
