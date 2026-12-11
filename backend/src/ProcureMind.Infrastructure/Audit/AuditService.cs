using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Audit;
using ProcureMind.Domain.Audit;
using ProcureMind.Domain.Common;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Audit;

/// <summary>
/// Append-only audit writer. No update or delete path is exposed to the application.
/// </summary>
public class AuditService : IAuditService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<AuditService> _logger;

    public AuditService(
        ProcureMindDbContext dbContext,
        IHttpContextAccessor httpContextAccessor,
        ILogger<AuditService> logger)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
    }

    public async Task RecordAsync(AuditRecord record, CancellationToken cancellationToken = default)
    {
        var httpContext = _httpContextAccessor.HttpContext;
        var correlationId = httpContext?.Items[CorrelationHeaders.ItemKey] as string
            ?? httpContext?.TraceIdentifier;

        _dbContext.AuditLogs.Add(new AuditLog
        {
            ActorUserId = record.ActorUserId,
            Action = record.Action,
            EntityType = record.EntityType,
            EntityId = record.EntityId,
            BeforeJson = record.BeforeJson,
            AfterJson = record.AfterJson,
            Reason = record.Reason,
            CorrelationId = correlationId,
            CreatedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Audit {Action} on {EntityType}/{EntityId} by {ActorUserId}",
            record.Action,
            record.EntityType,
            record.EntityId,
            record.ActorUserId);
    }
}
