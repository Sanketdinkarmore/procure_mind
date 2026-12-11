using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Ai;

/// <summary>
/// Usage tracking for AI extraction runs, built from the persisted extraction rows
/// so the numbers always match the database instead of a separate counter.
/// </summary>
public class AiUsageService : IAiUsageService
{
    private readonly ProcureMindDbContext _dbContext;

    public AiUsageService(ProcureMindDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AiUsageSummaryDto> GetSummaryAsync(
        int recentCount = 20,
        CancellationToken cancellationToken = default)
    {
        recentCount = Math.Clamp(recentCount, 1, 100);

        var runs = await _dbContext.QuotationExtractions
            .AsNoTracking()
            .OrderByDescending(extraction => extraction.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var providers = runs
            .GroupBy(run => new { run.Provider, run.Model })
            .Select(group => new AiUsageProviderSummary(
                group.Key.Provider,
                group.Key.Model,
                group.Count(),
                group.Count(run => run.Status == QuotationExtractionStatus.Passed),
                group.Count(run => run.Status == QuotationExtractionStatus.NeedsReview),
                group.Count(run => run.Status == QuotationExtractionStatus.Failed),
                SumOrNull(group.Select(run => run.InputTokens)),
                SumOrNull(group.Select(run => run.OutputTokens)),
                group.Sum(run => (long)run.ProcessingDurationMs)))
            .OrderByDescending(summary => summary.Runs)
            .ToList();

        var recent = runs
            .Take(recentCount)
            .Select(run => new AiUsageRecentRunDto(
                run.Id,
                run.QuotationId,
                run.QuotationDocumentId,
                run.Provider,
                run.Model,
                run.Status,
                run.ErrorMessage,
                run.InputTokens,
                run.OutputTokens,
                run.ProcessingDurationMs,
                run.CreatedAtUtc))
            .ToList();

        return new AiUsageSummaryDto(
            runs.Count,
            runs.Count(run => run.Status == QuotationExtractionStatus.Pending),
            runs.Count(run => run.Status == QuotationExtractionStatus.Passed),
            runs.Count(run => run.Status == QuotationExtractionStatus.NeedsReview),
            runs.Count(run => run.Status == QuotationExtractionStatus.Failed),
            SumOrNull(runs.Select(run => run.InputTokens)),
            SumOrNull(runs.Select(run => run.OutputTokens)),
            runs.Sum(run => (long)run.ProcessingDurationMs),
            providers,
            recent);
    }

    private static int? SumOrNull(IEnumerable<int?> values)
    {
        var present = values.Where(value => value.HasValue).Select(value => value!.Value).ToList();
        return present.Count == 0 ? null : present.Sum();
    }
}
