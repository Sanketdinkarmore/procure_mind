namespace ProcureMind.Application.Notifications;

public static class NotificationTypes
{
    public const string ApprovalRequired = "PURCHASE_REQUEST_APPROVAL_REQUIRED";
    public const string ApprovalDecided = "PURCHASE_REQUEST_APPROVAL_DECIDED";
    public const string PasswordReset = "PASSWORD_RESET_REQUESTED";
    public const string ApprovalEscalated = "PURCHASE_REQUEST_APPROVAL_ESCALATED";
    public const string InvoiceOverdue = "INVOICE_OVERDUE_REMINDER";
    public const string DailyDigest = "DAILY_PROCUREMENT_DIGEST";
}

/// <summary>
/// Email transport configuration. Demo mode is the default so the platform never
/// pretends to deliver a message it did not send.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    public string Mode { get; set; } = "Demo";

    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public bool UseStartTls { get; set; } = true;

    public string Username { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string FromAddress { get; set; } = "no-reply@procuremind.local";

    public string FromName { get; set; } = "ProcureMind AI";

    public bool IsRealMode => string.Equals(Mode, "Real", StringComparison.OrdinalIgnoreCase);

    public bool HasCredentials =>
        !string.IsNullOrWhiteSpace(Host)
        && !string.IsNullOrWhiteSpace(FromAddress)
        && !string.IsNullOrWhiteSpace(Username)
        && !string.IsNullOrWhiteSpace(Password);
}

public record EmailAttachment(string FileName, string ContentType, byte[] Content);

public record EmailEnvelope(
    string ToAddress,
    string? ToName,
    string Subject,
    string Body,
    IReadOnlyList<EmailAttachment>? Attachments = null);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailEnvelope envelope, CancellationToken cancellationToken = default);
}

public record EmailSendResult(bool Delivered, string? ProviderMessageId, string? Error);

public record NotificationDto(
    Guid Id,
    string Type,
    string Title,
    string Body,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    bool IsRead,
    DateTime CreatedAtUtc,
    DateTime? ReadAtUtc);

public record NotificationListQuery(
    bool UnreadOnly = false,
    int Page = 1,
    int PageSize = 20);

public record EmailModeDto(string Mode, bool RealDeliveryEnabled);

public record UnreadCountDto(int Count);

public record EmailMessageDto(
    Guid Id,
    string ToAddress,
    string? ToName,
    string Subject,
    string Body,
    ProcureMind.Domain.Notifications.EmailMode Mode,
    ProcureMind.Domain.Notifications.EmailStatus Status,
    string? RelatedEntityType,
    Guid? RelatedEntityId,
    string? ProviderMessageId,
    int AttemptCount,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? SentAtUtc);

public interface INotificationService
{
    Task NotifyApprovalRequiredAsync(
        ProcureMind.Domain.Procurement.PurchaseRequest request,
        ProcureMind.Domain.Procurement.ApprovalInstance instance,
        int stepNumber,
        CancellationToken cancellationToken = default);

    Task NotifyApprovalDecidedAsync(
        ProcureMind.Domain.Procurement.PurchaseRequest request,
        ProcureMind.Domain.Procurement.ApprovalInstance instance,
        ProcureMind.Domain.Procurement.ApprovalDecision decision,
        CancellationToken cancellationToken = default);

    Task<Common.PagedResult<NotificationDto>> GetMineAsync(
        NotificationListQuery query,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default);

    Task MarkAllReadAsync(CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Delivers a password reset link through the configured email transport. The
    /// caller stays responsible for not revealing whether the address exists.
    /// </summary>
    Task SendPasswordResetAsync(
        string email,
        string? displayName,
        string resetLink,
        CancellationToken cancellationToken = default);

    EmailModeDto GetEmailMode();

    Task<Common.PagedResult<EmailMessageDto>> GetOutboxAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>Warns the approvers and administrators when an approval step breaches its SLA.</summary>
    Task NotifyApprovalEscalatedAsync(
        ProcureMind.Domain.Procurement.PurchaseRequest request,
        ProcureMind.Domain.Procurement.ApprovalInstance instance,
        int stepNumber,
        int hoursWaiting,
        CancellationToken cancellationToken = default);

    /// <summary>Queues one digest email per opted-in user who has work waiting.</summary>
    Task<int> SendDailyDigestsAsync(CancellationToken cancellationToken = default);
}
