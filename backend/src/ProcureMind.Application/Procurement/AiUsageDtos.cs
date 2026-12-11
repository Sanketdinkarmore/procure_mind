using ProcureMind.Domain.Procurement;

namespace ProcureMind.Application.Procurement;

public record AiUsageProviderSummary(
    string Provider,
    string Model,
    int Runs,
    int Passed,
    int NeedsReview,
    int Failed,
    int? InputTokens,
    int? OutputTokens,
    long TotalDurationMs);

public record AiUsageRecentRunDto(
    Guid Id,
    Guid QuotationId,
    Guid QuotationDocumentId,
    string Provider,
    string Model,
    QuotationExtractionStatus Status,
    string? ErrorMessage,
    int? InputTokens,
    int? OutputTokens,
    int ProcessingDurationMs,
    DateTime CreatedAtUtc);

public record AiUsageSummaryDto(
    int TotalRuns,
    int PendingRuns,
    int PassedRuns,
    int NeedsReviewRuns,
    int FailedRuns,
    int? TotalInputTokens,
    int? TotalOutputTokens,
    long TotalDurationMs,
    IReadOnlyList<AiUsageProviderSummary> Providers,
    IReadOnlyList<AiUsageRecentRunDto> RecentRuns);

public interface IAiUsageService
{
    Task<AiUsageSummaryDto> GetSummaryAsync(
        int recentCount = 20,
        CancellationToken cancellationToken = default);
}
