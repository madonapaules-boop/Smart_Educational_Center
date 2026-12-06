using SmartCenter.BLL.Common;
using SmartCenter.BLL.Dtos;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Interfaces;

// ═══════════ HANDOFF ═══════════════════════════════════════════════════════
// Task:        T2.1 + T2.2 | Owner: Foundation + People/Academic | Status: DONE
// What exists: All shared cross-task BLL interfaces defined in Part 5.4:
//              ICurrentUserService, IOwnershipService, IAuditService,
//              INotificationService, IPdfService, IPaymentGateway, IAiService,
//              IEmailSender, and IConflictChecker (T2.2).
// ═══════════════════════════════════════════════════════════════════════════

public interface ICurrentUserService
{
    string? UserId { get; }
    string? Email { get; }
    string? RoleName { get; }
    bool IsAuthenticated { get; }
    int? StudentId { get; }
    int? ParentId { get; }
    int? TeacherId { get; }
    int? AssistantId { get; }
    bool IsInRole(string role);
}

public interface IOwnershipService
{
    Task<bool> CanAccessStudentAsync(int studentId, CancellationToken ct = default);
    Task<bool> CanAccessGroupAsync(int groupId, CancellationToken ct = default);
    Task<bool> CanAccessSessionAsync(int sessionId, CancellationToken ct = default);
    Task<bool> CanAccessAssignmentAsync(int assignmentId, CancellationToken ct = default);
    Task<bool> CanAccessSubmissionAsync(int submissionId, CancellationToken ct = default);
    Task<bool> CanAccessQuizAsync(int quizId, CancellationToken ct = default);
    Task<bool> CanAccessSubscriptionAsync(int subscriptionId, CancellationToken ct = default);
    Task<bool> CanAccessPaymentAsync(int paymentId, CancellationToken ct = default);
    Task<bool> HasAssistantPermissionAsync(string permissionKey, CancellationToken ct = default);
}

public interface IAuditService
{
    /// <summary>
    /// Stages an AuditLog row on the shared scoped DbContext WITHOUT calling SaveChangesAsync (Part 13.2).
    /// </summary>
    void Stage(
        string action,
        string entityName,
        string entityId,
        object? oldValue = null,
        object? newValue = null,
        string? ipAddress = null);
}

public interface INotificationService
{
    /// <summary>
    /// Stages an in-app Notification row on the shared scoped DbContext WITHOUT calling SaveChangesAsync (Part 13.2).
    /// </summary>
    void StageInApp(
        string userId,
        string title,
        string message,
        NotificationType type = NotificationType.System,
        string? linkUrl = null);

    Task<int> GetUnreadCountAsync(string userId, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationDto>> GetRecentForUserAsync(string userId, int take = 20, CancellationToken ct = default);
    Task<PagedResult<NotificationDto>> GetPagedForUserAsync(string userId, bool unreadOnly, int pageNumber, int pageSize, CancellationToken ct = default);
    Task MarkAsReadAsync(int notificationId, string userId, CancellationToken ct = default);
    Task MarkAllAsReadAsync(string userId, CancellationToken ct = default);
    Task SendDirectAsync(string userId, string title, string message, NotificationType type, string? linkUrl = null, bool sendEmail = false, CancellationToken ct = default);
    string BuildWhatsAppLink(string? phone, string prefilledText);
}

/// <summary>
/// Interface only in T2.1; receipt generation implemented in T2.5, reports & progress PDF in T3.2.
/// </summary>
public interface IPdfService
{
    Task<byte[]> GeneratePaymentReceiptAsync(int paymentId, CancellationToken ct = default);
    Task<byte[]> GenerateStudentProgressReportAsync(int studentId, CancellationToken ct = default);
    Task<byte[]> GenerateFinancialReportPdfAsync(FinancialReportDto report, CancellationToken ct = default);
    Task<byte[]> GenerateAttendanceReportPdfAsync(AttendanceReportDto report, CancellationToken ct = default);
    Task<byte[]> GeneratePerformanceReportPdfAsync(PerformanceReportDto report, CancellationToken ct = default);
}

/// <summary>
/// Interface only in T2.1; Paymob Sandbox and Mock adapters implemented in T3.1.
/// </summary>
public interface IPaymentGateway
{
    Task<PaymentIntentResult> CreatePaymentIntentAsync(PaymentIntentRequest request, CancellationToken ct = default);
    bool VerifyWebhookSignature(string payload, string hmacHeader);
    PaymentWebhookResult ParseWebhook(string payload);
    Task<bool> QueryTransactionStatusAsync(string providerTransactionId, CancellationToken ct = default);
}

/// <summary>
/// Stub implementation in T2.1; full Local + Advanced providers implemented in T3.3.
/// </summary>
public interface IAiService
{
    Task<RiskScoreResultDto> ComputeRiskAsync(int studentId, CancellationToken ct = default);
    Task<LectureSummaryDto> SummarizeLectureAsync(string text, CancellationToken ct = default);
    Task<IReadOnlyList<DraftQuestionDto>> GenerateQuestionsAsync(string text, int count, int topicId, CancellationToken ct = default);
    Task<StudyPlanDto> BuildStudyPlanAsync(int studentId, CancellationToken ct = default);
}

/// <summary>
/// Dev stub in T2.1; MailKit SMTP implementation in T3.1.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>
/// Schedule and enrollment overlap detection across Teacher, Room, and Student (BR-02, T2.2).
/// </summary>
public interface IConflictChecker
{
    Task<ConflictResultDto> HasScheduleConflictAsync(
        int teacherId,
        int roomId,
        int termId,
        DayOfWeek day,
        TimeSpan startTime,
        TimeSpan endTime,
        int? excludeScheduleId = null,
        int? groupId = null,
        CancellationToken ct = default);

    Task<ConflictResultDto> HasStudentConflictAsync(
        int studentId,
        int groupId,
        int? excludeGroupId = null,
        CancellationToken ct = default);

    Task<ConflictResultDto> HasSessionConflictAsync(
        int groupId,
        int roomId,
        DateTime startAtUtc,
        DateTime endAtUtc,
        int? excludeSessionId = null,
        CancellationToken ct = default);
}
