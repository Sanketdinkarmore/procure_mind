namespace ProcureMind.Application.Audit;

public record AuditRecord(
    Guid? ActorUserId,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? BeforeJson = null,
    string? AfterJson = null,
    string? Reason = null);

public interface IAuditService
{
    Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default);
}
