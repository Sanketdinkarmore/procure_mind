using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public class QuotationDocumentService : IQuotationDocumentService
{
    private static readonly string[] WriteRoles =
    [
        RoleNames.Admin,
        RoleNames.ProcurementOfficer
    ];

    private static readonly string[] GlobalReadRoles =
    [
        RoleNames.Admin,
        RoleNames.ProcurementOfficer,
        RoleNames.FinanceOfficer
    ];

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IFileStorage _fileStorage;
    private readonly IQuotationExtractionQueue _extractionQueue;
    private readonly ILogger<QuotationDocumentService> _logger;

    public QuotationDocumentService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService,
        IFileStorage fileStorage,
        IQuotationExtractionQueue extractionQueue,
        ILogger<QuotationDocumentService> logger)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
        _fileStorage = fileStorage;
        _extractionQueue = extractionQueue;
        _logger = logger;
    }

    public async Task<QuotationDocumentDto> UploadAsync(
        Guid quotationId,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanWrite();
        await EnsureCanViewQuotationAsync(quotationId, cancellationToken);

        if (fileSize <= 0)
        {
            throw new AppException("The uploaded file is empty.", 400);
        }

        if (fileSize > QuotationUploadRules.MaxFileSizeBytes)
        {
            throw new AppException("Quotation files must be 10 MB or smaller.", 400);
        }

        var resolvedContentType = QuotationUploadRules.ResolveContentType(contentType, fileName);
        if (!QuotationUploadRules.IsAllowed(resolvedContentType))
        {
            throw new AppException(
                "Only PDF, TXT, Markdown, PNG or JPEG quotation files can be uploaded.",
                415);
        }

        byte[] bytes;
        using (var buffer = new MemoryStream())
        {
            await content.CopyToAsync(buffer, cancellationToken);
            bytes = buffer.ToArray();
        }

        if (bytes.Length == 0)
        {
            throw new AppException("The uploaded file is empty.", 400);
        }

        if (bytes.Length > QuotationUploadRules.MaxFileSizeBytes)
        {
            throw new AppException("Quotation files must be 10 MB or smaller.", 400);
        }

        var document = new QuotationDocument
        {
            QuotationId = quotationId,
            OriginalFileName = SafeFileName(fileName, resolvedContentType),
            ContentType = resolvedContentType,
            FileSize = bytes.Length,
            Sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            UploadedByUserId = userId,
            Status = QuotationDocumentStatus.Uploaded
        };

        document.StorageKey =
            $"quotations/{quotationId}/documents/{document.Id}{QuotationUploadRules.ExtensionFor(resolvedContentType)}";

        await _fileStorage.StoreAsync(
            document.StorageKey,
            new MemoryStream(bytes),
            resolvedContentType,
            cancellationToken);

        _dbContext.QuotationDocuments.Add(document);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "QuotationDocument.Uploaded",
            nameof(QuotationDocument),
            document.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                document.QuotationId,
                document.OriginalFileName,
                document.ContentType,
                document.FileSize,
                document.Sha256Hash
            })), cancellationToken);

        return MapDocument(document, null);
    }

    public async Task<IReadOnlyList<QuotationDocumentDto>> GetDocumentsAsync(
        Guid quotationId,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();
        await EnsureCanViewQuotationAsync(quotationId, cancellationToken);

        var documents = await _dbContext.QuotationDocuments
            .AsNoTracking()
            .Where(document => document.QuotationId == quotationId)
            .OrderByDescending(document => document.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        if (documents.Count == 0)
        {
            return [];
        }

        var documentIds = documents.Select(document => document.Id).ToList();
        var extractions = await _dbContext.QuotationExtractions
            .AsNoTracking()
            .Where(extraction => documentIds.Contains(extraction.QuotationDocumentId))
            .OrderByDescending(extraction => extraction.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var latest = extractions
            .GroupBy(extraction => extraction.QuotationDocumentId)
            .ToDictionary(group => group.Key, group => group.First());

        return documents
            .Select(document => MapDocument(document, latest.GetValueOrDefault(document.Id)))
            .ToList();
    }

    public async Task<QuotationDocumentFile> DownloadAsync(
        Guid quotationId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();
        await EnsureCanViewQuotationAsync(quotationId, cancellationToken);

        var document = await _dbContext.QuotationDocuments
            .AsNoTracking()
            .SingleOrDefaultAsync(
                entity => entity.Id == documentId && entity.QuotationId == quotationId,
                cancellationToken)
            ?? throw new AppException("Quotation document not found.", 404);

        var stream = await _fileStorage.OpenReadAsync(document.StorageKey, cancellationToken)
            ?? throw new AppException("The stored quotation file could not be found.", 404);

        return new QuotationDocumentFile(stream, document.ContentType, document.OriginalFileName);
    }

    public async Task<QuotationExtractionDto> ExtractAsync(
        Guid quotationId,
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanWrite();
        await EnsureCanViewQuotationAsync(quotationId, cancellationToken);

        var document = await _dbContext.QuotationDocuments
            .SingleOrDefaultAsync(
                entity => entity.Id == documentId && entity.QuotationId == quotationId,
                cancellationToken)
            ?? throw new AppException("Quotation document not found.", 404);

        var extraction = new QuotationExtraction
        {
            QuotationId = quotationId,
            QuotationDocumentId = document.Id,
            Provider = "Pending",
            PromptVersion = QuotationExtractionPrompt.Version,
            CreatedByUserId = userId,
            Status = QuotationExtractionStatus.Pending
        };

        _dbContext.QuotationExtractions.Add(extraction);
        await SaveAsync(cancellationToken);

        await _extractionQueue.EnqueueAsync(extraction.Id, cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "QuotationDocument.ExtractionQueued",
            nameof(QuotationExtraction),
            extraction.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                extraction.QuotationId,
                extraction.QuotationDocumentId,
                extraction.PromptVersion
            })), cancellationToken);

        return MapExtraction(extraction);
    }

    public async Task ApplyExtractionAsync(
        Guid quotationId,
        Guid documentId,
        ApplyQuotationExtractionRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanWrite();
        await EnsureCanViewQuotationAsync(quotationId, cancellationToken);

        var documentExists = await _dbContext.QuotationDocuments
            .AnyAsync(
                entity => entity.Id == documentId && entity.QuotationId == quotationId,
                cancellationToken);

        if (!documentExists)
        {
            throw new AppException("Quotation document not found.", 404);
        }

        var quotation = await _dbContext.Quotations
            .SingleOrDefaultAsync(entity => entity.Id == quotationId, cancellationToken)
            ?? throw new AppException("Quotation not found.", 404);

        var existingItems = await _dbContext.QuotationItems
            .Where(entity => entity.QuotationId == quotationId)
            .ToListAsync(cancellationToken);

        var beforeJson = JsonSerializer.Serialize(new
        {
            quotation.QuotationNumber,
            quotation.Subtotal,
            quotation.TaxTotal,
            quotation.DiscountTotal,
            quotation.GrandTotal,
            ItemCount = existingItems.Count
        });

        if (request.QuotationNumber is not null)
        {
            quotation.QuotationNumber = TrimToNull(request.QuotationNumber);
        }

        if (request.QuotationDate is not null)
        {
            quotation.QuotationDate = request.QuotationDate.Value;
        }

        if (request.ExpiryDate is not null)
        {
            quotation.ExpiryDate = request.ExpiryDate.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.CurrencyCode))
        {
            quotation.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        }

        if (request.DeliveryDays is not null)
        {
            quotation.DeliveryDays = request.DeliveryDays;
        }

        if (request.WarrantyMonths is not null)
        {
            quotation.WarrantyMonths = request.WarrantyMonths;
        }

        if (request.PaymentTerms is not null)
        {
            quotation.PaymentTerms = TrimToNull(request.PaymentTerms);
        }

        _dbContext.QuotationItems.RemoveRange(existingItems);

        var items = request.Items ?? [];
        foreach (var itemRequest in items)
        {
            _dbContext.QuotationItems.Add(new QuotationItem
            {
                QuotationId = quotation.Id,
                Description = itemRequest.Description.Trim(),
                Quantity = itemRequest.Quantity,
                UnitPrice = itemRequest.UnitPrice,
                TaxRate = itemRequest.TaxRate,
                Discount = itemRequest.Discount,
                LineTotal = QuotationCalculator.CalculateLineTotal(
                    itemRequest.Quantity,
                    itemRequest.UnitPrice,
                    itemRequest.TaxRate,
                    itemRequest.Discount),
                MatchedPurchaseRequestItemId = itemRequest.MatchedPurchaseRequestItemId
            });
        }

        var totals = QuotationCalculator.CalculateTotals(items);
        quotation.Subtotal = totals.Subtotal;
        quotation.TaxTotal = totals.TaxTotal;
        quotation.DiscountTotal = totals.DiscountTotal;
        quotation.GrandTotal = totals.GrandTotal;
        quotation.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Quotation.ExtractionApplied",
            nameof(Quotation),
            quotation.Id,
            BeforeJson: beforeJson,
            AfterJson: JsonSerializer.Serialize(new
            {
                documentId,
                quotation.QuotationNumber,
                quotation.CurrencyCode,
                quotation.Subtotal,
                quotation.TaxTotal,
                quotation.DiscountTotal,
                quotation.GrandTotal,
                ItemCount = items.Count
            })), cancellationToken);
    }

    private static QuotationDocumentDto MapDocument(
        QuotationDocument document,
        QuotationExtraction? extraction) =>
        new(
            document.Id,
            document.QuotationId,
            document.OriginalFileName,
            document.ContentType,
            document.FileSize,
            document.Status,
            document.CreatedAtUtc,
            extraction is null ? null : MapExtraction(extraction));

    private static QuotationExtractionDto MapExtraction(QuotationExtraction extraction)
    {
        QuotationExtractionDraftDto? data = null;

        if (!string.IsNullOrWhiteSpace(extraction.ExtractedJson))
        {
            try
            {
                data = QuotationExtractionParser.Parse(extraction.ExtractedJson);
            }
            catch (InvalidOperationException)
            {
                data = null;
            }
        }

        return new QuotationExtractionDto(
            extraction.Id,
            extraction.QuotationDocumentId,
            extraction.Provider,
            extraction.Model,
            extraction.PromptVersion,
            extraction.Status,
            extraction.ErrorMessage,
            extraction.ConfidenceSummary,
            extraction.InputTokens,
            extraction.OutputTokens,
            extraction.ProcessingDurationMs,
            extraction.CreatedAtUtc,
            data);
    }

    private static string SafeFileName(string fileName, string contentType)
    {
        var name = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"quotation{QuotationUploadRules.ExtensionFor(contentType)}";
        }

        return name.Length <= 255 ? name : name[..255];
    }

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private void EnsureCanWrite()
    {
        if (!WriteRoles.Any(_currentUser.IsInRole))
        {
            throw new AppException("You do not have permission to manage quotation documents.", 403);
        }
    }

    private bool CanViewAll => GlobalReadRoles.Any(_currentUser.IsInRole);

    private bool IsDepartmentManager => _currentUser.IsInRole(RoleNames.DepartmentManager);

    private async Task EnsureCanViewQuotationAsync(Guid quotationId, CancellationToken cancellationToken)
    {
        var quotation = await _dbContext.Quotations
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == quotationId, cancellationToken)
            ?? throw new AppException("Quotation not found.", 404);

        await EnsureCanViewRfqAsync(quotation.RfqId, cancellationToken);
    }

    private async Task EnsureCanViewRfqAsync(Guid rfqId, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        if (CanViewAll)
        {
            var exists = await _dbContext.Rfqs.AnyAsync(entity => entity.Id == rfqId, cancellationToken);
            if (!exists)
            {
                throw new AppException("RFQ not found.", 404);
            }

            return;
        }

        var rfq = await _dbContext.Rfqs
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == rfqId, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == rfq.PurchaseRequestId, cancellationToken)
            ?? throw new AppException("The source purchase request for this RFQ no longer exists.", 409);

        if (request.RequesterId == userId)
        {
            return;
        }

        if (IsDepartmentManager)
        {
            var departmentId = await _dbContext.Users
                .Where(user => user.Id == userId)
                .Select(user => user.DepartmentId)
                .SingleOrDefaultAsync(cancellationToken);

            if (departmentId is not null && departmentId == request.DepartmentId)
            {
                return;
            }
        }

        throw new AppException("You do not have access to this RFQ.", 403);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            _logger.LogError(exception, "Could not save a quotation document change.");
            throw new AppException("Could not save the quotation document.", 409);
        }
    }
}
