using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Notifications;

public class EmailMessage : EntityBase
{
    public string ToAddress { get; set; } = string.Empty;

    public string? ToName { get; set; }

    public string Subject { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public EmailMode Mode { get; set; } = EmailMode.Demo;

    public EmailStatus Status { get; set; } = EmailStatus.Queued;

    public string? RelatedEntityType { get; set; }

    public Guid? RelatedEntityId { get; set; }

    public string? ProviderMessageId { get; set; }

    public int AttemptCount { get; set; }

    public string? LastError { get; set; }

    public DateTime? SentAtUtc { get; set; }
}
