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
/// Runs a queued quotation extraction. It operates on an already-authorized,
/// persisted Pending extraction row, so no request user context is required.
/// </summary>
public class QuotationExtractionProcessor
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly IDocumentTextExtractor _textExtractor;
    private readonly IQuotationExtractionProvider _extractionProvider;
    private readonly IAuditService _auditService;
    private readonly ILogger<QuotationExtractionProcessor> _logger;

    public QuotationExtractionProcessor(
        ProcureMindDbContext dbContext,
        IFileStorage fileStorage,
        IDocumentTextExtractor textExtractor,
        IQuotationExtractionProvider extractionProvider,
        IAuditService auditService,
        ILogger<QuotationExtractionProcessor> logger)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _textExtractor = textExtractor;
        _extractionProvider = extractionProvider;
        _auditService = auditService;
        _logger = logger;
    }

    public async Task ProcessAsync(Guid extractionId, CancellationToken cancellationToken = default)
    {
        var extraction = await _dbContext.QuotationExtractions
            .SingleOrDefaultAsync(entity => entity.Id == extractionId, cancellationToken);

        if (extraction is null || extraction.Status != QuotationExtractionStatus.Pending)
        {
            return;
        }

        var document = await _dbContext.QuotationDocuments
            .SingleOrDefaultAsync(
                entity => entity.Id == extraction.QuotationDocumentId,
                cancellationToken);

        var stopwatch = Stopwatch.StartNew();

        if (document is null)
        {
            MarkFailed(extraction, "The quotation document no longer exists.", stopwatch);
            await SaveAsync(cancellationToken);
            return;
        }

        try
        {
            var stream = await _fileStorage.OpenReadAsync(document.StorageKey, cancellationToken)
                ?? throw new AppException("The stored quotation file could not be found.", 404);

            string text;
            await using (stream)
            {
                text = await _textExtractor.ExtractAsync(
                    stream,
                    document.ContentType,
                    document.OriginalFileName,
                    cancellationToken);
            }

            var result = await _extractionProvider.ExtractQuotationAsync(
                document.OriginalFileName,
                text,
                cancellationToken);

            stopwatch.Stop();

            var draft = QuotationExtractionParser.Parse(result.RawJson);

            extraction.Provider = result.Provider;
            extraction.Model = result.Model;
            extraction.ExtractedJson = result.RawJson;
            extraction.InputTokens = result.InputTokens;
            extraction.OutputTokens = result.OutputTokens;
            extraction.ProcessingDurationMs = result.ProcessingDurationMs;
            extraction.ConfidenceSummary = AverageConfidence(draft);
            extraction.Status = draft.Items.Count == 0 || draft.TotalMismatches.Count > 0
                ? QuotationExtractionStatus.NeedsReview
                : QuotationExtractionStatus.Passed;

            document.Status = QuotationDocumentStatus.Extracted;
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
                "Quotation extraction failed for document {DocumentId}.",
                document.Id);

            MarkFailed(
                extraction,
                exception is AppException
                    ? exception.Message
                    : "Quotation extraction failed. Check the API logs for details.",
                stopwatch);
            document.Status = QuotationDocumentStatus.Failed;
        }

        document.UpdatedAtUtc = DateTime.UtcNow;
        _dbContext.QuotationExtractions.Update(extraction);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            extraction.CreatedByUserId,
            "QuotationDocument.ExtractionRun",
            nameof(QuotationExtraction),
            extraction.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                extraction.QuotationId,
                extraction.QuotationDocumentId,
                extraction.Provider,
                extraction.Model,
                extraction.PromptVersion,
                extraction.Status,
                extraction.ProcessingDurationMs
            })), cancellationToken);
    }

    private static void MarkFailed(
        QuotationExtraction extraction,
        string message,
        Stopwatch stopwatch)
    {
        extraction.Status = QuotationExtractionStatus.Failed;
        extraction.ErrorMessage = message.Length <= 1000 ? message : message[..1000];
        extraction.ProcessingDurationMs = (int)stopwatch.ElapsedMilliseconds;
    }

    private static decimal? AverageConfidence(QuotationExtractionDraftDto draft)
    {
        var values = draft.Items
            .Where(item => item.Confidence.HasValue)
            .Select(item => item.Confidence!.Value)
            .ToList();

        return values.Count == 0 ? null : Math.Round(values.Average(), 2);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Could not save a quotation extraction result.");
        }
    }
}
