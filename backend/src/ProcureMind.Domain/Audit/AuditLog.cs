using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Audit;

public class AuditLog : EntityBase
{
    public Guid? ActorUserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string EntityType { get; set; } = string.Empty;

    public Guid? EntityId { get; set; }

    public string? BeforeJson { get; set; }

    public string? AfterJson { get; set; }

    public string? Reason { get; set; }

    public string? CorrelationId { get; set; }
}
