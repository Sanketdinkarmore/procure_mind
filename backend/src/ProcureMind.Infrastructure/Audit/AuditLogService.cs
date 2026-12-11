using System.Text;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Audit;

public class AuditLogService : IAuditLogService
{
    private readonly ProcureMindDbContext _dbContext;

    public AuditLogService(ProcureMindDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PagedResult<AuditLogDto>> GetPagedAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var logs = await FilterAsync(query, cancellationToken);
        var total = logs.Count;

        var rows = MapRows(
            logs.Skip((page - 1) * pageSize).Take(pageSize).ToList(),
            await ActorNamesAsync(logs, cancellationToken));

        return new PagedResult<AuditLogDto>(rows, page, pageSize, total);
    }

    public async Task<(byte[] Content, string FileName)> ExportCsvAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default)
    {
        // Exports follow the active filters and cap at 10,000 rows so one click cannot
        // produce an unbounded file.
        var logs = (await FilterAsync(query, cancellationToken)).Take(10_000).ToList();
        var actorNames = await ActorNamesAsync(logs, cancellationToken);
        var rows = MapRows(logs, actorNames);

        var builder = new StringBuilder();
        builder.AppendLine("Created (UTC),Actor,Action,Entity type,Entity id,Reason,Correlation id");

        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",", new[]
            {
                row.CreatedAtUtc.ToString("u"),
                row.ActorName,
                row.Action,
                row.EntityType,
                row.EntityId?.ToString() ?? string.Empty,
                row.Reason ?? string.Empty,
                row.CorrelationId ?? string.Empty
            }.Select(EscapeCsv)));
        }

        return (
            Encoding.UTF8.GetBytes(builder.ToString()),
            $"audit-log-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    public async Task<IReadOnlyList<AuditLogFilterOptionsDto>> GetFilterOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var pairs = await _dbContext.AuditLogs
            .AsNoTracking()
            .Select(log => new { log.EntityType, log.Action })
            .Distinct()
            .ToListAsync(cancellationToken);

        return pairs
            .GroupBy(pair => pair.EntityType)
            .OrderBy(group => group.Key)
            .Select(group => new AuditLogFilterOptionsDto(
                group.Key,
                group.Select(pair => pair.Action).Distinct().OrderBy(action => action).ToList()))
            .ToList();
    }

    private async Task<List<Domain.Audit.AuditLog>> FilterAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var logs = _dbContext.AuditLogs.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            logs = logs.Where(log => log.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.Action))
        {
            logs = logs.Where(log => log.Action == query.Action);
        }

        if (query.ActorUserId is { } actorUserId)
        {
            logs = logs.Where(log => log.ActorUserId == actorUserId);
        }

        if (query.EntityId is { } entityId)
        {
            logs = logs.Where(log => log.EntityId == entityId);
        }

        if (query.From is { } from)
        {
            var fromUtc = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            logs = logs.Where(log => log.CreatedAtUtc >= fromUtc);
        }

        if (query.To is { } to)
        {
            var toUtc = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            logs = logs.Where(log => log.CreatedAtUtc < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var actorIds = await _dbContext.Users
                .AsNoTracking()
                .Where(user =>
                    (user.FirstName + " " + user.LastName).Contains(term)
                    || (user.Email != null && user.Email.Contains(term)))
                .Select(user => user.Id)
                .ToListAsync(cancellationToken);

            logs = logs.Where(log =>
                log.Action.Contains(term)
                || log.EntityType.Contains(term)
                || (log.Reason != null && log.Reason.Contains(term))
                || (log.CorrelationId != null && log.CorrelationId.Contains(term))
                || (log.ActorUserId != null && actorIds.Contains(log.ActorUserId.Value)));
        }

        return await logs
            .OrderByDescending(log => log.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    private async Task<Dictionary<Guid, string>> ActorNamesAsync(
        IReadOnlyList<Domain.Audit.AuditLog> logs,
        CancellationToken cancellationToken)
    {
        var actorUserIds = logs
            .Where(log => log.ActorUserId != null)
            .Select(log => log.ActorUserId!.Value)
            .Distinct()
            .ToList();

        return await _dbContext.Users
            .AsNoTracking()
            .Where(user => actorUserIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = (user.FirstName + " " + user.LastName).Trim()
            })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);
    }

    private static List<AuditLogDto> MapRows(
        IReadOnlyList<Domain.Audit.AuditLog> logs,
        Dictionary<Guid, string> actorNames) =>
        logs.Select(log => new AuditLogDto(
            log.Id,
            log.ActorUserId,
            log.ActorUserId is { } actorId
                ? actorNames.GetValueOrDefault(actorId, "Unknown user")
                : "System",
            log.Action,
            log.EntityType,
            log.EntityId,
            log.Reason,
            log.CorrelationId,
            log.CreatedAtUtc)).ToList();

    private static string EscapeCsv(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
}
