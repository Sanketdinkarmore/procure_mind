using ProcureMind.Application.Common;

namespace ProcureMind.Application.Audit;

public record AuditLogQuery(
    string? Search = null,
    string? EntityType = null,
    string? Action = null,
    Guid? ActorUserId = null,
    Guid? EntityId = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int Page = 1,
    int PageSize = 50);

public record AuditLogDto(
    Guid Id,
    Guid? ActorUserId,
    string ActorName,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? Reason,
    string? CorrelationId,
    DateTime CreatedAtUtc);

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName)> ExportCsvAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AuditLogFilterOptionsDto>> GetFilterOptionsAsync(
        CancellationToken cancellationToken = default);
}

public record AuditLogFilterOptionsDto(string EntityType, IReadOnlyList<string> Actions);
