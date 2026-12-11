using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Runs a queued AI comparison. The model only ever sees the deterministic fact
/// sheet, and its answer is rejected unless it references a quotation of this RFQ.
/// </summary>
public class QuotationComparisonProcessor
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly IQuotationComparisonAdvisor _advisor;
    private readonly IAuditService _auditService;
    private readonly ILogger<QuotationComparisonProcessor> _logger;

    public QuotationComparisonProcessor(
        ProcureMindDbContext dbContext,
        IQuotationComparisonAdvisor advisor,
        IAuditService auditService,
        ILogger<QuotationComparisonProcessor> logger)
    {
        _dbContext = dbContext;
        _advisor = advisor;
        _auditService = auditService;
        _logger = logger;
    }

    public async Task ProcessAsync(Guid recommendationId, CancellationToken cancellationToken = default)
    {
        var recommendation = await _dbContext.AiRecommendations
            .SingleOrDefaultAsync(entity => entity.Id == recommendationId, cancellationToken);

        if (recommendation is null || recommendation.Status != AiRecommendationStatus.Pending)
        {
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        recommendation.Status = AiRecommendationStatus.Running;
        recommendation.StartedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var rfq = await _dbContext.Rfqs
                .AsNoTracking()
                .Include(entity => entity.Items)
                .Include(entity => entity.Vendors)
                .SingleOrDefaultAsync(entity => entity.Id == recommendation.RfqId, cancellationToken)
                ?? throw new AppException("RFQ not found.", 404);

            var evaluation = await QuotationComparisonData.EvaluateAsync(
                _dbContext,
                rfq,
                cancellationToken);

            if (evaluation.Quotations.Count == 0)
            {
                throw new AppException("There are no quotations to compare yet.", 409);
            }

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var factSheet = QuotationComparisonFactSheet.Build(rfq, evaluation, today);

            var result = await _advisor.RecommendAsync(factSheet, cancellationToken);

            stopwatch.Stop();

            var allowed = evaluation.Quotations
                .ToDictionary(quotation => quotation.QuotationId, quotation => quotation.VendorId);

            var content = QuotationComparisonParser.Parse(result.RawJson, allowed);

            recommendation.RecommendationJson = JsonSerializer.Serialize(content);
            recommendation.Provider = result.Provider;
            recommendation.Model = result.Model;
            recommendation.InputTokens = result.InputTokens;
            recommendation.OutputTokens = result.OutputTokens;
            recommendation.ProcessingDurationMs = result.ProcessingDurationMs;
            recommendation.ErrorMessage = null;
            recommendation.Status = AiRecommendationStatus.Succeeded;
            recommendation.CompletedAtUtc = DateTime.UtcNow;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            stopwatch.Stop();
            _logger.LogWarning(
                exception,
                "AI quotation comparison failed for RFQ {RfqId}.",
                recommendation.RfqId);

            recommendation.Status = AiRecommendationStatus.Failed;
            recommendation.ErrorMessage = exception is AppException
                ? Truncate(exception.Message, 1000)
                : "The AI comparison failed. Deterministic comparison is unaffected.";
            recommendation.ProcessingDurationMs = (int)stopwatch.ElapsedMilliseconds;
            recommendation.CompletedAtUtc = DateTime.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            recommendation.GeneratedByUserId,
            "Rfq.AiRecommendationCompleted",
            nameof(AiRecommendation),
            recommendation.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                recommendation.RfqId,
                recommendation.Status,
                recommendation.Provider,
                recommendation.Model,
                recommendation.PromptVersion,
                recommendation.ProcessingDurationMs
            })), cancellationToken);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
