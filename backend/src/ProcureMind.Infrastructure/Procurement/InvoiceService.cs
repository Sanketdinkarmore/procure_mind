using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Notifications;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Vendor invoice intake, AI extraction, deterministic three-way matching and
/// finance decisions. The model fills fields; every financial result is calculated
/// here from the purchase order and the accepted goods.
/// </summary>
public class InvoiceService : IInvoiceService
{
    private static readonly InvoiceStatus[] EditableStatuses =
    [
        InvoiceStatus.Uploaded,
        InvoiceStatus.Processing,
        InvoiceStatus.NeedsReview,
        InvoiceStatus.Matched,
        InvoiceStatus.Discrepancy
    ];

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IFileStorage _fileStorage;
    private readonly IDocumentTextExtractor _textExtractor;
    private readonly IAiJsonExtractor _aiJsonExtractor;
    private readonly IEmailSender _emailSender;
    private readonly EmailOptions _emailOptions;

    public InvoiceService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService,
        IFileStorage fileStorage,
        IDocumentTextExtractor textExtractor,
        IAiJsonExtractor aiJsonExtractor,
        IEmailSender emailSender,
        IOptions<EmailOptions> emailOptions)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
        _fileStorage = fileStorage;
        _textExtractor = textExtractor;
        _aiJsonExtractor = aiJsonExtractor;
        _emailSender = emailSender;
        _emailOptions = emailOptions.Value;
    }

    public async Task<PagedResult<InvoiceSummaryDto>> GetPagedAsync(
        InvoiceListQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<Invoice> invoices = _dbContext.Invoices.AsNoTracking();

        if (!CanViewAll)
        {
            var accessible = await AccessiblePurchaseOrderIdsAsync(userId, cancellationToken);
            invoices = invoices.Where(invoice =>
                invoice.PurchaseOrderId != null && accessible.Contains(invoice.PurchaseOrderId.Value));
        }

        if (query.VendorId is { } vendorId)
        {
            invoices = invoices.Where(invoice => invoice.VendorId == vendorId);
        }

        if (query.PurchaseOrderId is { } purchaseOrderId)
        {
            invoices = invoices.Where(invoice => invoice.PurchaseOrderId == purchaseOrderId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ParseStatus(query.Status);
            invoices = invoices.Where(invoice => invoice.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var normalized = InvoiceNumbering.Normalize(search);
            var vendorIds = await _dbContext.Vendors
                .AsNoTracking()
                .Where(vendor => vendor.LegalName.Contains(search))
                .Select(vendor => vendor.Id)
                .ToListAsync(cancellationToken);

            invoices = invoices.Where(invoice =>
                (invoice.InvoiceNumber != null && invoice.InvoiceNumber.Contains(search))
                || (invoice.NormalizedInvoiceNumber != null
                    && invoice.NormalizedInvoiceNumber.Contains(normalized))
                || vendorIds.Contains(invoice.VendorId));
        }

        var total = await invoices.CountAsync(cancellationToken);
        var items = await invoices
            .OrderByDescending(invoice => invoice.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var details = await BuildSummariesAsync(items, cancellationToken);

        return new PagedResult<InvoiceSummaryDto>(details, page, pageSize, total);
    }

    public async Task<PagedResult<PaymentRowDto>> GetPaymentsPagedAsync(
        PaymentListQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<InvoicePayment> payments = _dbContext.InvoicePayments.AsNoTracking();

        if (query.From is { } from)
        {
            payments = payments.Where(payment => payment.PaymentDate >= from);
        }

        if (query.To is { } to)
        {
            payments = payments.Where(payment => payment.PaymentDate <= to);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var invoiceIds = await _dbContext.Invoices
                .AsNoTracking()
                .Where(invoice =>
                    (invoice.InvoiceNumber != null && invoice.InvoiceNumber.Contains(term))
                    || _dbContext.Vendors.Any(vendor =>
                        vendor.Id == invoice.VendorId && vendor.LegalName.Contains(term)))
                .Select(invoice => invoice.Id)
                .ToListAsync(cancellationToken);

            payments = payments.Where(payment =>
                payment.PaymentReference.Contains(term) || invoiceIds.Contains(payment.InvoiceId));
        }

        var total = await payments.CountAsync(cancellationToken);
        var items = await payments
            .OrderByDescending(payment => payment.PaymentDate)
            .ThenByDescending(payment => payment.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var pageInvoiceIds = items.Select(payment => payment.InvoiceId).Distinct().ToList();
        var invoices = await _dbContext.Invoices
            .AsNoTracking()
            .Where(invoice => pageInvoiceIds.Contains(invoice.Id))
            .Select(invoice => new
            {
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.VendorId,
                invoice.PurchaseOrderId
            })
            .ToDictionaryAsync(invoice => invoice.Id, cancellationToken);

        var vendorIds = invoices.Values.Select(invoice => invoice.VendorId).Distinct().ToList();
        var vendorNames = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var poIds = invoices.Values
            .Where(invoice => invoice.PurchaseOrderId != null)
            .Select(invoice => invoice.PurchaseOrderId!.Value)
            .Distinct()
            .ToList();
        var poNumbers = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(order => poIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, order => order.PoNumber, cancellationToken);

        var recorderIds = items.Select(payment => payment.RecordedByUserId).Distinct().ToList();
        var recorderNames = await _dbContext.Users
            .AsNoTracking()
            .Where(user => recorderIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = (user.FirstName + " " + user.LastName).Trim()
            })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);

        var rows = items.Select(payment =>
        {
            var invoice = invoices.GetValueOrDefault(payment.InvoiceId);
            return new PaymentRowDto(
                payment.Id,
                payment.InvoiceId,
                invoice?.InvoiceNumber,
                invoice?.VendorId ?? Guid.Empty,
                invoice is null
                    ? "Unknown vendor"
                    : vendorNames.GetValueOrDefault(invoice.VendorId, "Unknown vendor"),
                invoice?.PurchaseOrderId,
                invoice?.PurchaseOrderId is { } poId ? poNumbers.GetValueOrDefault(poId) : null,
                payment.PaymentDate,
                payment.Amount,
                payment.CurrencyCode,
                payment.PaymentMethod,
                payment.PaymentReference,
                recorderNames.GetValueOrDefault(payment.RecordedByUserId, "Unknown user"),
                payment.CreatedAtUtc);
        }).ToList();

        return new PagedResult<PaymentRowDto>(rows, page, pageSize, total);
    }

    public async Task<InvoiceDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var invoice = await LoadAsync(id, tracking: false, cancellationToken);
        await EnsureCanViewAsync(invoice, RequireUserId(), cancellationToken);
        return await MapAsync(invoice, cancellationToken);
    }

    public async Task<InvoiceDto> CreateAsync(
        CreateInvoiceRequest request,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanManage();

        if (fileSize <= 0)
        {
            throw new AppException("The uploaded invoice file is empty.", 400);
        }

        if (fileSize > InvoiceUploadRules.MaxFileSizeBytes)
        {
            throw new AppException("Invoice files must be 10 MB or smaller.", 400);
        }

        var resolvedContentType = InvoiceUploadRules.ResolveContentType(contentType, fileName);
        if (!InvoiceUploadRules.IsAllowed(resolvedContentType))
        {
            throw new AppException(
                $"Only {InvoiceUploadRules.AllowedDescription} invoice files can be uploaded.",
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
            throw new AppException("The uploaded invoice file is empty.", 400);
        }

        if (bytes.Length > InvoiceUploadRules.MaxFileSizeBytes)
        {
            throw new AppException("Invoice files must be 10 MB or smaller.", 400);
        }

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == request.VendorId, cancellationToken)
            ?? throw new AppException("Vendor not found.", 404);

        PurchaseOrder? order = null;
        if (request.PurchaseOrderId is { } purchaseOrderId)
        {
            order = await _dbContext.PurchaseOrders
                .AsNoTracking()
                .SingleOrDefaultAsync(entity => entity.Id == purchaseOrderId, cancellationToken)
                ?? throw new AppException("Purchase order not found.", 404);

            if (order.VendorId != vendor.Id)
            {
                throw new AppException(
                    "The selected purchase order belongs to a different vendor.", 400);
            }
        }

        var normalized = InvoiceNumbering.Normalize(request.InvoiceNumber);
        if (normalized.Length > 0)
        {
            await EnsureNoDuplicateAsync(vendor.Id, normalized, null, cancellationToken);
        }

        var invoice = new Invoice
        {
            VendorId = vendor.Id,
            PurchaseOrderId = order?.Id,
            InvoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
                ? null
                : request.InvoiceNumber.Trim(),
            NormalizedInvoiceNumber = normalized.Length == 0 ? null : normalized,
            InvoiceDate = request.InvoiceDate,
            DueDate = request.DueDate,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? order?.CurrencyCode ?? "INR"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            Notes = request.Notes?.Trim(),
            OriginalFileName = SafeFileName(fileName, resolvedContentType),
            ContentType = resolvedContentType,
            FileSize = bytes.Length,
            Sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            UploadedByUserId = userId,
            Status = InvoiceStatus.Uploaded
        };

        invoice.StorageKey =
            $"invoices/{invoice.Id}/invoice{InvoiceUploadRules.ExtensionFor(resolvedContentType)}";

        await _fileStorage.StoreAsync(
            invoice.StorageKey,
            new MemoryStream(bytes),
            resolvedContentType,
            cancellationToken);

        _dbContext.Invoices.Add(invoice);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.Uploaded",
            invoice.Id,
            after: new
            {
                invoice.InvoiceNumber,
                invoice.VendorId,
                invoice.PurchaseOrderId,
                invoice.OriginalFileName,
                invoice.FileSize,
                invoice.CurrencyCode
            },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(invoice.Id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> ExtractAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanManage();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);
        EnsureEditable(invoice);

        invoice.Status = InvoiceStatus.Processing;
        invoice.ExtractionError = null;
        await _dbContext.SaveChangesAsync(cancellationToken);

        try
        {
            var stream = await _fileStorage.OpenReadAsync(invoice.StorageKey, cancellationToken)
                ?? throw new AppException("The stored invoice file could not be found.", 404);

            string text;
            await using (stream)
            {
                text = await _textExtractor.ExtractAsync(
                    stream,
                    invoice.ContentType,
                    invoice.OriginalFileName,
                    cancellationToken);
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new AppException("No readable text was found in the invoice document.", 422);
            }

            var result = await _aiJsonExtractor.ExtractAsync(
                new AiJsonExtractionRequest(
                    InvoiceExtractionPrompt.System,
                    InvoiceExtractionPrompt.BuildUserPrompt(invoice.OriginalFileName, text)),
                cancellationToken);

            var parsed = InvoiceExtractionParser.Parse(result.RawJson);
            await ApplyExtractionAsync(invoice, parsed, cancellationToken);

            invoice.ExtractedJson = result.RawJson;
            invoice.ExtractionProvider = result.Provider;
            invoice.ExtractionModel = result.Model;
            invoice.ExtractionDurationMs = result.ProcessingDurationMs;
            invoice.ExtractionError = null;
            invoice.Status = InvoiceStatus.NeedsReview;
            await _dbContext.SaveChangesAsync(cancellationToken);

            await AuditAsync(
                userId,
                "Invoice.Extracted",
                invoice.Id,
                after: new
                {
                    result.Provider,
                    result.Model,
                    result.InputTokens,
                    result.OutputTokens,
                    result.ProcessingDurationMs,
                    parsed.Warnings
                },
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            invoice.Status = InvoiceStatus.NeedsReview;
            invoice.ExtractionError = exception is AppException
                ? exception.Message
                : "Invoice extraction failed. Check the API logs for details.";
            invoice.ExtractedJson = null;

            // Keep the original failure visible even if this status update also fails.
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Ignored: the extraction error below is the meaningful one.
            }

            throw exception is AppException appException
                ? appException
                : new AppException(invoice.ExtractionError, 502);
        }

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> UpdateAsync(
        Guid id,
        UpdateInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanManage();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);
        EnsureEditable(invoice);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new AppException("A reason is required when changing invoice data.", 400);
        }

        if (request.PurchaseOrderId is { } purchaseOrderId)
        {
            var order = await _dbContext.PurchaseOrders
                .AsNoTracking()
                .SingleOrDefaultAsync(entity => entity.Id == purchaseOrderId, cancellationToken)
                ?? throw new AppException("Purchase order not found.", 404);

            if (order.VendorId != invoice.VendorId)
            {
                throw new AppException(
                    "The selected purchase order belongs to a different vendor.", 400);
            }

            if (string.Equals(order.CurrencyCode, invoice.CurrencyCode, StringComparison.OrdinalIgnoreCase)
                is false
                && request.Subtotal == 0
                && request.GrandTotal == 0)
            {
                invoice.CurrencyCode = order.CurrencyCode;
            }
        }

        var normalized = InvoiceNumbering.Normalize(request.InvoiceNumber);
        if (normalized.Length > 0)
        {
            await EnsureNoDuplicateAsync(invoice.VendorId, normalized, invoice.Id, cancellationToken);
        }

        var before = new
        {
            invoice.InvoiceNumber,
            invoice.PurchaseOrderId,
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.CurrencyCode,
            invoice.Subtotal,
            invoice.TaxTotal,
            invoice.DiscountTotal,
            invoice.GrandTotal
        };

        invoice.InvoiceNumber = string.IsNullOrWhiteSpace(request.InvoiceNumber)
            ? null
            : request.InvoiceNumber.Trim();
        invoice.NormalizedInvoiceNumber = normalized.Length == 0 ? null : normalized;
        invoice.PurchaseOrderId = request.PurchaseOrderId;
        invoice.InvoiceDate = request.InvoiceDate;
        invoice.DueDate = request.DueDate;
        invoice.CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
            ? invoice.CurrencyCode
            : request.CurrencyCode.Trim().ToUpperInvariant();
        invoice.Subtotal = request.Subtotal;
        invoice.TaxTotal = request.TaxTotal;
        invoice.DiscountTotal = request.DiscountTotal;
        invoice.GrandTotal = request.GrandTotal;
        invoice.Notes = request.Notes?.Trim();
        invoice.IsDuplicate = normalized.Length > 0 && await HasDuplicateAsync(
            invoice.VendorId,
            normalized,
            invoice.Id,
            cancellationToken);
        invoice.Status = InvoiceStatus.NeedsReview;

        ReplaceItems(invoice, request.Items);
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.Updated",
            invoice.Id,
            before: before,
            after: new
            {
                invoice.InvoiceNumber,
                invoice.PurchaseOrderId,
                invoice.InvoiceDate,
                invoice.DueDate,
                invoice.CurrencyCode,
                invoice.Subtotal,
                invoice.TaxTotal,
                invoice.DiscountTotal,
                invoice.GrandTotal,
                Items = invoice.Items.Count
            },
            reason: request.Reason.Trim(),
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> MatchAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanManage();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);
        EnsureEditable(invoice);

        if (invoice.PurchaseOrderId is not { } purchaseOrderId)
        {
            throw new AppException(
                "Associate the invoice with a purchase order before matching.", 400);
        }

        if (invoice.Items.Count == 0)
        {
            throw new AppException(
                "The invoice has no lines. Extract the document or enter the lines before matching.",
                400);
        }

        var order = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Include(entity => entity.Items)
            .Include(entity => entity.Receipts)
                .ThenInclude(receipt => receipt.Lines)
            .SingleOrDefaultAsync(entity => entity.Id == purchaseOrderId, cancellationToken)
            ?? throw new AppException("Purchase order not found.", 404);

        var discrepancyDrafts = new List<InvoiceDiscrepancyDraft>();

        if (invoice.IsDuplicate)
        {
            discrepancyDrafts.Add(new InvoiceDiscrepancyDraft(
                "REFERENCE",
                "A unique invoice number",
                "Duplicate invoice number",
                "HIGH",
                "This vendor already has an invoice with the same number. Duplicates cannot be approved for payment."));
        }

        LinkInvoiceItemsToOrder(invoice, order);

        var accepted = order.Receipts
            .SelectMany(receipt => receipt.Lines)
            .GroupBy(line => line.PurchaseOrderItemId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.AcceptedQuantity));

        var lines = invoice.Items
            .Select(item =>
            {
                var orderedItem = item.PurchaseOrderItemId is { } lineId
                    ? order.Items.SingleOrDefault(candidate => candidate.Id == lineId)
                    : null;

                return orderedItem is null
                    ? new InvoiceMatchingLine(
                        item.Description,
                        0m,
                        0m,
                        item.UnitPrice,
                        item.TaxRate,
                        0m,
                        item.Quantity,
                        item.UnitPrice,
                        item.TaxRate,
                        item.LineTotal)
                    : new InvoiceMatchingLine(
                        orderedItem.Description,
                        orderedItem.Quantity,
                        accepted.GetValueOrDefault(orderedItem.Id),
                        orderedItem.UnitPrice,
                        orderedItem.TaxRate,
                        orderedItem.Discount,
                        item.Quantity,
                        item.UnitPrice,
                        item.TaxRate,
                        item.LineTotal);
            })
            .ToList();

        var outcome = InvoiceMatchingEngine.Match(new InvoiceMatchingExpectation(
            order.VendorId,
            invoice.VendorId,
            order.Id,
            invoice.PurchaseOrderId,
            order.CurrencyCode,
            invoice.CurrencyCode,
            invoice.Subtotal,
            invoice.TaxTotal,
            invoice.DiscountTotal,
            invoice.GrandTotal,
            lines));

        var discrepancies = discrepancyDrafts.Concat(outcome.Discrepancies).ToList();

        var result = new InvoiceMatchingResult
        {
            InvoiceId = invoice.Id,
            PurchaseOrderId = order.Id,
            Status = discrepancies.Count == 0
                ? InvoiceMatchingStatus.Matched
                : InvoiceMatchingStatus.Discrepancy,
            ExpectedSubtotal = outcome.ExpectedSubtotal,
            ExpectedTaxTotal = outcome.ExpectedTaxTotal,
            ExpectedGrandTotal = outcome.ExpectedGrandTotal,
            SummaryJson = JsonSerializer.Serialize(new
            {
                outcome.ExpectedSubtotal,
                outcome.ExpectedTaxTotal,
                outcome.ExpectedGrandTotal,
                InvoiceSubtotal = invoice.Subtotal,
                InvoiceTaxTotal = invoice.TaxTotal,
                InvoiceGrandTotal = invoice.GrandTotal,
                Discrepancies = discrepancies
            }),
            CalculatedByUserId = userId,
            Discrepancies = discrepancies
                .Select(draft => new InvoiceMatchingDiscrepancy
                {
                    Type = ParseDiscrepancyType(draft.Type),
                    ExpectedValue = draft.ExpectedValue,
                    ActualValue = draft.ActualValue,
                    Severity = ParseSeverity(draft.Severity),
                    Explanation = draft.Explanation
                })
                .ToList()
        };

        _dbContext.InvoiceMatchingResults.Add(result);

        invoice.Status = result.Status == InvoiceMatchingStatus.Matched
            ? InvoiceStatus.Matched
            : InvoiceStatus.Discrepancy;
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.Matched",
            invoice.Id,
            after: new
            {
                result.Status,
                outcome.ExpectedSubtotal,
                outcome.ExpectedTaxTotal,
                outcome.ExpectedGrandTotal,
                InvoiceGrandTotal = invoice.GrandTotal,
                DiscrepancyCount = discrepancies.Count,
                Discrepancies = discrepancies.Select(detail => new
                {
                    detail.Type,
                    detail.ExpectedValue,
                    detail.ActualValue,
                    detail.Severity
                })
            },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> ResolveDiscrepancyAsync(
        Guid id,
        Guid discrepancyId,
        ResolveInvoiceDiscrepancyRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanManage();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new AppException("A reason is required to resolve a discrepancy.", 400);
        }

        var discrepancy = invoice.MatchingResults
            .SelectMany(result => result.Discrepancies)
            .SingleOrDefault(candidate => candidate.Id == discrepancyId)
            ?? throw new AppException("Matching discrepancy not found.", 404);

        if (discrepancy.IsResolved)
        {
            throw new AppException("This discrepancy is already resolved.", 409);
        }

        discrepancy.IsResolved = true;
        discrepancy.ResolvedByUserId = userId;
        discrepancy.ResolutionReason = request.Reason.Trim();
        discrepancy.ResolvedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.DiscrepancyResolved",
            invoice.Id,
            after: new
            {
                discrepancy.Id,
                Type = discrepancy.Type,
                discrepancy.ExpectedValue,
                discrepancy.ActualValue
            },
            reason: discrepancy.ResolutionReason,
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> ApproveAsync(
        Guid id,
        ApproveInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanApprove();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);

        if (invoice.Status is InvoiceStatus.ApprovedForPayment
            or InvoiceStatus.PartiallyPaid
            or InvoiceStatus.Paid)
        {
            throw new AppException("This invoice has already been approved for payment.", 409);
        }

        if (invoice.Status is InvoiceStatus.Rejected or InvoiceStatus.Cancelled)
        {
            throw new AppException($"A {invoice.Status} invoice cannot be approved.", 409);
        }

        if (invoice.PurchaseOrderId is null)
        {
            throw new AppException(
                "Associate the invoice with a purchase order before approving it.", 400);
        }

        var latest = LatestMatching(invoice);
        if (latest is null)
        {
            throw new AppException("Run three-way matching before approving the invoice.", 400);
        }

        var unresolved = latest.Discrepancies.Count(discrepancy => !discrepancy.IsResolved);
        if (unresolved > 0)
        {
            throw new AppException(
                $"{unresolved} matching discrepancies must be resolved (or the invoice rejected) "
                + "before approval.",
                409);
        }

        if (invoice.IsDuplicate || await HasDuplicateAsync(
            invoice.VendorId,
            invoice.NormalizedInvoiceNumber,
            invoice.Id,
            cancellationToken))
        {
            throw new AppException(
                "A duplicate invoice number cannot be approved for payment.", 409);
        }

        invoice.Status = InvoiceStatus.ApprovedForPayment;
        invoice.ApprovedByUserId = userId;
        invoice.ApprovedAtUtc = DateTime.UtcNow;
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        _dbContext.InvoiceApprovals.Add(new InvoiceApproval
        {
            InvoiceId = invoice.Id,
            ApproverUserId = userId,
            Decision = InvoiceApprovalDecision.Approved,
            Comments = request.Comments?.Trim(),
            DecidedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.Approved",
            invoice.Id,
            after: new
            {
                invoice.InvoiceNumber,
                invoice.GrandTotal,
                invoice.CurrencyCode,
                MatchingResultId = latest.Id
            },
            reason: request.Comments?.Trim(),
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> RejectAsync(
        Guid id,
        RejectInvoiceRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanApprove();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new AppException("A reason is required to reject an invoice.", 400);
        }

        if (invoice.Status is InvoiceStatus.Paid or InvoiceStatus.PartiallyPaid)
        {
            throw new AppException("A paid invoice cannot be rejected.", 409);
        }

        if (invoice.Status == InvoiceStatus.Rejected)
        {
            throw new AppException("This invoice is already rejected.", 409);
        }

        invoice.Status = InvoiceStatus.Rejected;
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        _dbContext.InvoiceApprovals.Add(new InvoiceApproval
        {
            InvoiceId = invoice.Id,
            ApproverUserId = userId,
            Decision = InvoiceApprovalDecision.Rejected,
            Comments = request.Reason.Trim(),
            DecidedAtUtc = DateTime.UtcNow
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.Rejected",
            invoice.Id,
            after: new { invoice.InvoiceNumber, invoice.Status },
            reason: request.Reason.Trim(),
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<InvoiceDto> RecordPaymentAsync(
        Guid id,
        RecordInvoicePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        EnsureCanApprove();

        var invoice = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(invoice, userId, cancellationToken);

        if (invoice.Status is not (InvoiceStatus.ApprovedForPayment or InvoiceStatus.PartiallyPaid))
        {
            throw new AppException(
                "Record payments only after the invoice is approved for payment.", 409);
        }

        if (request.Amount <= 0)
        {
            throw new AppException("The payment amount must be greater than zero.", 400);
        }

        if (string.IsNullOrWhiteSpace(request.PaymentReference))
        {
            throw new AppException("A payment reference is required.", 400);
        }

        var paid = invoice.Payments.Sum(payment => payment.Amount);
        var remaining = invoice.GrandTotal - paid;

        if (request.Amount > remaining + 0.01m)
        {
            throw new AppException(
                $"The payment exceeds the remaining payable amount ({remaining:0.00} "
                + $"{invoice.CurrencyCode}).",
                400);
        }

        var payment = new InvoicePayment
        {
            InvoiceId = invoice.Id,
            PaymentReference = request.PaymentReference.Trim(),
            PaymentDate = request.PaymentDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Amount = request.Amount,
            CurrencyCode = invoice.CurrencyCode,
            PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod)
                ? "BankTransfer"
                : request.PaymentMethod.Trim(),
            RecordedByUserId = userId
        };

        _dbContext.InvoicePayments.Add(payment);

        paid += payment.Amount;
        invoice.Status = paid >= invoice.GrandTotal - 0.01m
            ? InvoiceStatus.Paid
            : InvoiceStatus.PartiallyPaid;
        invoice.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "Invoice.PaymentRecorded",
            invoice.Id,
            after: new
            {
                payment.PaymentReference,
                payment.PaymentDate,
                payment.Amount,
                payment.CurrencyCode,
                payment.PaymentMethod,
                invoice.Status,
                PaidTotal = paid,
                Remaining = invoice.GrandTotal - paid
            },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    /// <summary>
    /// Payables aging: unpaid approved invoices bucketed by how long they are past due.
    /// The due date is the invoice's own, falling back to 30 days from the invoice date.
    /// </summary>
    public async Task<InvoiceAgingSummaryDto> GetAgingAsync(
        InvoiceAgingQuery query,
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();

        var asOf = query.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var invoices = await _dbContext.Invoices
            .AsNoTracking()
            .Include(invoice => invoice.Payments)
            .Where(invoice => invoice.Status == InvoiceStatus.ApprovedForPayment
                || invoice.Status == InvoiceStatus.PartiallyPaid)
            .ToListAsync(cancellationToken);

        if (query.VendorId is { } vendorId)
        {
            invoices = invoices.Where(invoice => invoice.VendorId == vendorId).ToList();
        }

        var vendorIds = invoices.Select(invoice => invoice.VendorId).Distinct().ToList();
        var vendors = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var orderIds = invoices
            .Where(invoice => invoice.PurchaseOrderId != null)
            .Select(invoice => invoice.PurchaseOrderId!.Value)
            .Distinct()
            .ToList();

        var poNumbers = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(order => orderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, order => order.PoNumber, cancellationToken);

        var rows = invoices
            .Select(invoice =>
            {
                var outstanding = invoice.GrandTotal - invoice.Payments.Sum(payment => payment.Amount);
                var dueDate = invoice.DueDate
                    ?? (invoice.InvoiceDate?.AddDays(30) ?? DateOnly.FromDateTime(invoice.CreatedAtUtc));
                var daysOverdue = asOf.DayNumber - dueDate.DayNumber;

                return new { invoice, outstanding, dueDate, daysOverdue };
            })
            .Where(item => item.outstanding > 0)
            .Select(item => new InvoiceAgingRowDto(
                item.invoice.Id,
                item.invoice.InvoiceNumber,
                vendors.GetValueOrDefault(item.invoice.VendorId, "Unknown vendor"),
                item.invoice.PurchaseOrderId is { } poId ? poNumbers.GetValueOrDefault(poId) : null,
                item.dueDate,
                Math.Max(item.daysOverdue, 0),
                Bucket(item.daysOverdue),
                item.outstanding,
                item.invoice.CurrencyCode,
                item.invoice.Status))
            .OrderByDescending(row => row.DaysOverdue)
            .ToList();

        string[] buckets = ["CURRENT", "1-7", "8-30", "31-60", "60+"];

        // Amounts in different currencies are not comparable, so every total is kept
        // per currency instead of being summed into one figure.
        var currencies = rows
            .GroupBy(row => row.CurrencyCode)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new InvoiceAgingCurrencySummaryDto(
                group.Key,
                buckets.ToDictionary(
                    bucket => bucket,
                    bucket => group.Where(row => row.Bucket == bucket).Sum(row => row.OutstandingAmount)),
                group.Sum(row => row.OutstandingAmount),
                group.Where(row => row.DaysOverdue > 0).Sum(row => row.OutstandingAmount),
                group.Count(row => row.DaysOverdue > 0)))
            .ToList();

        return new InvoiceAgingSummaryDto(asOf, rows, currencies);
    }

    /// <summary>Emails each vendor one consolidated reminder for every overdue invoice.</summary>
    public async Task<OverdueReminderResultDto> SendOverdueRemindersAsync(
        CancellationToken cancellationToken = default)
    {
        EnsureCanManage();

        var aging = await GetAgingAsync(new InvoiceAgingQuery(), cancellationToken);
        var overdue = aging.Rows.Where(row => row.DaysOverdue > 0).ToList();

        if (overdue.Count == 0)
        {
            return new OverdueReminderResultDto(0, 0, 0, new Dictionary<string, decimal>());
        }

        var invoiceIds = overdue.Select(row => row.InvoiceId).ToList();
        var invoices = await _dbContext.Invoices
            .AsNoTracking()
            .Include(invoice => invoice.Payments)
            .Where(invoice => invoiceIds.Contains(invoice.Id))
            .ToDictionaryAsync(invoice => invoice.Id, cancellationToken);

        var vendorIds = overdue
            .Select(row => invoices[row.InvoiceId].VendorId)
            .Distinct()
            .ToList();

        var vendors = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToListAsync(cancellationToken);

        var sent = 0;
        var skipped = 0;
        var failed = 0;
        var mode = _emailOptions.IsRealMode ? EmailMode.Real : EmailMode.Demo;

        foreach (var vendor in vendors)
        {
            if (string.IsNullOrWhiteSpace(vendor.Email))
            {
                skipped += 1;
                continue;
            }

            var rows = overdue
                .Where(row => invoices[row.InvoiceId].VendorId == vendor.Id)
                .ToList();

            var body = new System.Text.StringBuilder();
            body.AppendLine($"Dear {vendor.ContactPerson},");
            body.AppendLine();
            body.AppendLine("Our records show the following invoices are past their due date.");
            body.AppendLine();

            foreach (var row in rows)
            {
                body.AppendLine(
                    $"  {row.InvoiceNumber ?? "(no number)"} — due {row.DueDate:yyyy-MM-dd}, "
                    + $"{row.DaysOverdue} day(s) overdue, {row.OutstandingAmount:N2} {row.CurrencyCode} outstanding"
                    + (row.PoNumber is null ? string.Empty : $", PO {row.PoNumber}"));
            }

            body.AppendLine();

            // One total per currency: a vendor billed in more than one currency must not
            // see the amounts added into a single figure.
            foreach (var currencyRows in rows
                .GroupBy(row => row.CurrencyCode)
                .OrderBy(group => group.Key, StringComparer.Ordinal))
            {
                body.AppendLine(
                    $"Total due: {currencyRows.Sum(row => row.OutstandingAmount):N2} {currencyRows.Key}");
            }
            body.AppendLine();
            body.AppendLine("If payment has already been made, please send the remittance details so we can reconcile it.");
            body.AppendLine();
            body.AppendLine("Kind regards,");
            body.AppendLine("Accounts Payable — ProcureMind AI");

            var email = new EmailMessage
            {
                ToAddress = vendor.Email,
                ToName = vendor.LegalName,
                Subject = $"Payment reminder: {rows.Count} overdue invoice(s)",
                Body = body.ToString(),
                Mode = mode,
                Status = EmailStatus.Queued,
                RelatedEntityType = NotificationTypes.InvoiceOverdue,
                RelatedEntityId = rows[0].InvoiceId,
                AttemptCount = 1
            };

            _dbContext.EmailMessages.Add(email);
            await _dbContext.SaveChangesAsync(cancellationToken);

            try
            {
                var result = await _emailSender.SendAsync(
                    new EmailEnvelope(email.ToAddress, email.ToName, email.Subject, email.Body),
                    cancellationToken);

                email.ProviderMessageId = result.ProviderMessageId;

                if (result.Delivered)
                {
                    email.Status = EmailStatus.Sent;
                    email.SentAtUtc = DateTime.UtcNow;
                    sent += 1;
                }
                else if (result.Error is not null)
                {
                    email.Status = EmailStatus.Failed;
                    email.LastError = result.Error.Length <= 1000 ? result.Error : result.Error[..1000];
                    failed += 1;
                }
                else
                {
                    email.Status = EmailStatus.Simulated;
                    sent += 1;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                email.Status = EmailStatus.Failed;
                email.LastError = exception.Message.Length <= 1000
                    ? exception.Message
                    : exception.Message[..1000];
                failed += 1;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return new OverdueReminderResultDto(
            sent,
            skipped,
            failed,
            overdue
                .GroupBy(row => row.CurrencyCode)
                .ToDictionary(group => group.Key, group => group.Sum(row => row.OutstandingAmount)));
    }

    private static string Bucket(int daysOverdue) => daysOverdue switch
    {
        <= 0 => "CURRENT",
        <= 7 => "1-7",
        <= 30 => "8-30",
        <= 60 => "31-60",
        _ => "60+"
    };

    public async Task<InvoiceDocumentFile> GetDocumentAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var invoice = await _dbContext.Invoices
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            ?? throw new AppException("Invoice not found.", 404);

        await EnsureCanViewAsync(invoice, userId, cancellationToken);

        var stream = await _fileStorage.OpenReadAsync(invoice.StorageKey, cancellationToken)
            ?? throw new AppException("The stored invoice file could not be found.", 404);

        return new InvoiceDocumentFile(stream, invoice.ContentType, invoice.OriginalFileName);
    }

    // ---------------------------------------------------------------- helpers

    private async Task ApplyExtractionAsync(
        Invoice invoice,
        ExtractedInvoice parsed,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(parsed.InvoiceNumber))
        {
            var normalized = InvoiceNumbering.Normalize(parsed.InvoiceNumber);
            invoice.InvoiceNumber = parsed.InvoiceNumber.Trim();
            invoice.NormalizedInvoiceNumber = normalized;
            invoice.IsDuplicate = normalized.Length > 0 && await HasDuplicateAsync(
                invoice.VendorId,
                normalized,
                invoice.Id,
                cancellationToken);
        }

        invoice.InvoiceDate ??= parsed.InvoiceDate;
        invoice.DueDate ??= parsed.DueDate;

        if (!string.IsNullOrWhiteSpace(parsed.Currency))
        {
            invoice.CurrencyCode = parsed.Currency.Trim().ToUpperInvariant();
        }

        if (parsed.Subtotal is { } subtotal && subtotal > 0)
        {
            invoice.Subtotal = subtotal;
        }

        if (parsed.TaxTotal is { } taxTotal)
        {
            invoice.TaxTotal = taxTotal;
        }

        if (parsed.DiscountTotal is { } discountTotal)
        {
            invoice.DiscountTotal = discountTotal;
        }

        if (parsed.GrandTotal is { } grandTotal && grandTotal > 0)
        {
            invoice.GrandTotal = grandTotal;
        }

        if (parsed.Items.Count > 0)
        {
            ReplaceItems(
                invoice,
                parsed.Items
                    .Select(item => new InvoiceLineInput(
                        null,
                        item.Description,
                        item.Quantity ?? 0m,
                        item.UnitPrice ?? 0m,
                        item.TaxRate ?? 0m,
                        item.LineTotal))
                    .ToList());
            invoice.Subtotal = parsed.Subtotal ?? invoice.Items.Sum(item => item.LineTotal);
            invoice.GrandTotal = parsed.GrandTotal
                ?? invoice.Subtotal + invoice.TaxTotal - invoice.DiscountTotal;
        }

        if (invoice.PurchaseOrderId is null && !string.IsNullOrWhiteSpace(parsed.PurchaseOrderNumber))
        {
            var poNumber = parsed.PurchaseOrderNumber.Trim();
            var candidate = await _dbContext.PurchaseOrders
                .AsNoTracking()
                .Where(order => order.PoNumber == poNumber)
                .Select(order => new { order.Id, order.VendorId })
                .SingleOrDefaultAsync(cancellationToken);

            if (candidate is not null && candidate.VendorId == invoice.VendorId)
            {
                invoice.PurchaseOrderId = candidate.Id;
            }
        }
    }

    private void ReplaceItems(Invoice invoice, IReadOnlyList<InvoiceLineInput> lines)
    {
        if (invoice.Items.Count > 0)
        {
            _dbContext.InvoiceItems.RemoveRange(invoice.Items);
        }

        invoice.Items.Clear();

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line.Description))
            {
                continue;
            }

            var computed = line.Quantity * line.UnitPrice * (1m + (line.TaxRate / 100m));
            var item = new InvoiceItem
            {
                InvoiceId = invoice.Id,
                PurchaseOrderItemId = line.PurchaseOrderItemId,
                Description = line.Description.Trim(),
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                TaxRate = line.TaxRate,
                LineTotal = line.LineTotal ?? Math.Round(computed, 2)
            };

            // Add explicitly: a line reached only through the parent's collection can be
            // treated as an existing row by change detection and updated instead of inserted.
            _dbContext.InvoiceItems.Add(item);
            invoice.Items.Add(item);
        }
    }

    private static void LinkInvoiceItemsToOrder(Invoice invoice, PurchaseOrder order)
    {
        foreach (var item in invoice.Items)
        {
            if (item.PurchaseOrderItemId is not null)
            {
                continue;
            }

            var key = ComparableText(item.Description);
            var matches = order.Items
                .Where(candidate =>
                {
                    var candidateKey = ComparableText(candidate.Description);
                    return candidateKey == key
                        || candidateKey.Contains(key, StringComparison.Ordinal)
                        || key.Contains(candidateKey, StringComparison.Ordinal);
                })
                .ToList();

            if (matches.Count == 1)
            {
                item.PurchaseOrderItemId = matches[0].Id;
            }
        }
    }

    private static string ComparableText(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private async Task<Invoice> LoadAsync(
        Guid id,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.Invoices
            .Include(entity => entity.Items)
            .Include(entity => entity.MatchingResults)
                .ThenInclude(result => result.Discrepancies)
            .Include(entity => entity.Approvals)
            .Include(entity => entity.Payments)
            .AsQueryable();

        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            ?? throw new AppException("Invoice not found.", 404);
    }

    private async Task<InvoiceDto> MapAsync(Invoice invoice, CancellationToken cancellationToken)
    {
        var vendorName = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendor.Id == invoice.VendorId)
            .Select(vendor => vendor.LegalName)
            .SingleOrDefaultAsync(cancellationToken) ?? "Unknown vendor";

        var poNumber = invoice.PurchaseOrderId is { } purchaseOrderId
            ? await _dbContext.PurchaseOrders
                .AsNoTracking()
                .Where(order => order.Id == purchaseOrderId)
                .Select(order => order.PoNumber)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        var userIds = invoice.Approvals.Select(approval => approval.ApproverUserId)
            .Concat(invoice.Payments.Select(payment => payment.RecordedByUserId))
            .Concat(invoice.MatchingResults.Select(result => result.CalculatedByUserId))
            .Append(invoice.UploadedByUserId)
            .Concat(invoice.ApprovedByUserId is { } approver ? new[] { approver } : [])
            .Distinct()
            .ToList();

        var names = await _dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = (user.FirstName + " " + user.LastName).Trim()
            })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);

        string NameFor(Guid userId) =>
            names.TryGetValue(userId, out var name) && !string.IsNullOrWhiteSpace(name)
                ? name
                : "Unknown user";

        var paid = invoice.Payments.Sum(payment => payment.Amount);

        return new InvoiceDto(
            invoice.Id,
            invoice.InvoiceNumber,
            invoice.VendorId,
            vendorName,
            invoice.PurchaseOrderId,
            poNumber,
            invoice.InvoiceDate,
            invoice.DueDate,
            invoice.CurrencyCode,
            invoice.Subtotal,
            invoice.TaxTotal,
            invoice.DiscountTotal,
            invoice.GrandTotal,
            paid,
            Math.Round(invoice.GrandTotal - paid, 2),
            invoice.Status,
            invoice.IsDuplicate,
            invoice.Notes,
            invoice.OriginalFileName,
            invoice.ContentType,
            invoice.FileSize,
            invoice.ExtractedJson,
            invoice.ExtractionProvider,
            invoice.ExtractionModel,
            invoice.ExtractionError,
            invoice.ExtractionDurationMs,
            NameFor(invoice.UploadedByUserId),
            invoice.ApprovedByUserId is { } approvedBy ? NameFor(approvedBy) : null,
            invoice.ApprovedAtUtc,
            invoice.CreatedAtUtc,
            invoice.Items
                .OrderBy(item => item.Description)
                .Select(item => new InvoiceItemDto(
                    item.Id,
                    item.PurchaseOrderItemId,
                    item.Description,
                    item.Quantity,
                    item.UnitPrice,
                    item.TaxRate,
                    item.LineTotal))
                .ToList(),
            invoice.MatchingResults
                .OrderByDescending(result => result.CalculatedAtUtc)
                .Select(result => new InvoiceMatchingResultDto(
                    result.Id,
                    result.Status,
                    result.ExpectedSubtotal,
                    result.ExpectedTaxTotal,
                    result.ExpectedGrandTotal,
                    result.CalculatedAtUtc,
                    NameFor(result.CalculatedByUserId),
                    result.Discrepancies
                        .OrderBy(discrepancy => discrepancy.CreatedAtUtc)
                        .Select(discrepancy => new InvoiceDiscrepancyDto(
                            discrepancy.Id,
                            discrepancy.Type,
                            discrepancy.ExpectedValue,
                            discrepancy.ActualValue,
                            discrepancy.Severity,
                            discrepancy.Explanation,
                            discrepancy.IsResolved,
                            discrepancy.ResolutionReason,
                            discrepancy.ResolvedAtUtc))
                        .ToList()))
                .ToList(),
            invoice.Approvals
                .OrderByDescending(approval => approval.DecidedAtUtc)
                .Select(approval => new InvoiceApprovalDto(
                    approval.Id,
                    approval.Decision,
                    NameFor(approval.ApproverUserId),
                    approval.Comments,
                    approval.DecidedAtUtc))
                .ToList(),
            invoice.Payments
                .OrderByDescending(payment => payment.PaymentDate)
                .Select(payment => new InvoicePaymentDto(
                    payment.Id,
                    payment.PaymentReference,
                    payment.PaymentDate,
                    payment.Amount,
                    payment.CurrencyCode,
                    payment.PaymentMethod,
                    payment.Status.ToString().ToUpperInvariant(),
                    NameFor(payment.RecordedByUserId),
                    payment.CreatedAtUtc))
                .ToList());
    }

    private async Task<List<InvoiceSummaryDto>> BuildSummariesAsync(
        IReadOnlyList<Invoice> invoices,
        CancellationToken cancellationToken)
    {
        if (invoices.Count == 0)
        {
            return [];
        }

        var vendorIds = invoices.Select(invoice => invoice.VendorId).Distinct().ToList();
        var vendorNames = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var purchaseOrderIds = invoices
            .Where(invoice => invoice.PurchaseOrderId is not null)
            .Select(invoice => invoice.PurchaseOrderId!.Value)
            .Distinct()
            .ToList();

        var poNumbers = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(order => purchaseOrderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, order => order.PoNumber, cancellationToken);

        var paidTotals = await _dbContext.InvoicePayments
            .AsNoTracking()
            .Where(payment => invoices.Select(invoice => invoice.Id).Contains(payment.InvoiceId))
            .GroupBy(payment => payment.InvoiceId)
            .Select(group => new { InvoiceId = group.Key, Total = group.Sum(payment => payment.Amount) })
            .ToDictionaryAsync(entry => entry.InvoiceId, entry => entry.Total, cancellationToken);

        return invoices
            .Select(invoice => new InvoiceSummaryDto(
                invoice.Id,
                invoice.InvoiceNumber,
                invoice.VendorId,
                vendorNames.GetValueOrDefault(invoice.VendorId, "Unknown vendor"),
                invoice.PurchaseOrderId,
                invoice.PurchaseOrderId is { } id ? poNumbers.GetValueOrDefault(id) : null,
                invoice.InvoiceDate,
                invoice.DueDate,
                invoice.CurrencyCode,
                invoice.GrandTotal,
                paidTotals.GetValueOrDefault(invoice.Id),
                invoice.Status,
                invoice.IsDuplicate,
                invoice.CreatedAtUtc))
            .ToList();
    }

    private static InvoiceMatchingResult? LatestMatching(Invoice invoice) =>
        invoice.MatchingResults
            .OrderByDescending(result => result.CalculatedAtUtc)
            .FirstOrDefault();

    private static void EnsureEditable(Invoice invoice)
    {
        if (!EditableStatuses.Contains(invoice.Status))
        {
            throw new AppException(
                $"A {invoice.Status} invoice can no longer be edited.", 409);
        }
    }

    private async Task EnsureCanViewAsync(
        Invoice invoice,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (CanViewAll)
        {
            return;
        }

        if (invoice.PurchaseOrderId is not { } purchaseOrderId)
        {
            throw new AppException("You do not have access to this invoice.", 403);
        }

        var accessible = await AccessiblePurchaseOrderIdsAsync(userId, cancellationToken);
        if (!accessible.Contains(purchaseOrderId))
        {
            throw new AppException("You do not have access to this invoice.", 403);
        }
    }

    private async Task<HashSet<Guid>> AccessiblePurchaseOrderIdsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        Guid? departmentId = null;

        if (_currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            departmentId = await _dbContext.Users
                .AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.DepartmentId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var requestIds = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(request => request.RequesterId == userId
                || (departmentId != null && request.DepartmentId == departmentId))
            .Select(request => request.Id)
            .ToListAsync(cancellationToken);

        return (await _dbContext.PurchaseOrders
                .AsNoTracking()
                .Where(order => requestIds.Contains(order.PurchaseRequestId))
                .Select(order => order.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    private async Task EnsureNoDuplicateAsync(
        Guid vendorId,
        string normalizedInvoiceNumber,
        Guid? excludeInvoiceId,
        CancellationToken cancellationToken)
    {
        if (await HasDuplicateAsync(vendorId, normalizedInvoiceNumber, excludeInvoiceId, cancellationToken))
        {
            throw new AppException(
                $"Invoice {normalizedInvoiceNumber} already exists for this vendor. "
                + "Duplicate invoices cannot be approved for payment.",
                409);
        }
    }

    private async Task<bool> HasDuplicateAsync(
        Guid vendorId,
        string? normalizedInvoiceNumber,
        Guid? excludeInvoiceId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(normalizedInvoiceNumber))
        {
            return false;
        }

        return await _dbContext.Invoices
            .AsNoTracking()
            .AnyAsync(invoice =>
                invoice.VendorId == vendorId
                && invoice.NormalizedInvoiceNumber == normalizedInvoiceNumber
                && invoice.Id != excludeInvoiceId
                && invoice.Status != InvoiceStatus.Cancelled
                && invoice.Status != InvoiceStatus.Rejected,
                cancellationToken);
    }

    private void EnsureCanManage()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.FinanceOfficer))
        {
            throw new AppException(
                "Only an administrator or finance officer can manage invoices.", 403);
        }
    }

    private void EnsureCanApprove()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.FinanceOfficer))
        {
            throw new AppException(
                "Only an administrator or finance officer can approve invoices.", 403);
        }
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Sign in to continue.", 401);

    private bool CanViewAll =>
        _currentUser.IsInRole(RoleNames.Admin)
        || _currentUser.IsInRole(RoleNames.FinanceOfficer)
        || _currentUser.IsInRole(RoleNames.ProcurementOfficer);

    private async Task AuditAsync(
        Guid userId,
        string action,
        Guid invoiceId,
        object? before = null,
        object? after = null,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await _auditService.RecordAsync(new AuditRecord(
            userId,
            action,
            nameof(Invoice),
            invoiceId,
            BeforeJson: before is null ? null : JsonSerializer.Serialize(before, JsonOptions),
            AfterJson: after is null ? null : JsonSerializer.Serialize(after, JsonOptions),
            Reason: reason), cancellationToken);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static InvoiceStatus ParseStatus(string value) =>
        Enum.TryParse<InvoiceStatus>(value, ignoreCase: true, out var status)
            ? status
            : throw new AppException($"Unknown invoice status '{value}'.", 400);

    private static InvoiceDiscrepancyType ParseDiscrepancyType(string value) =>
        Enum.TryParse<InvoiceDiscrepancyType>(value, ignoreCase: true, out var type)
            ? type
            : InvoiceDiscrepancyType.Total;

    private static InvoiceDiscrepancySeverity ParseSeverity(string value) =>
        Enum.TryParse<InvoiceDiscrepancySeverity>(value, ignoreCase: true, out var severity)
            ? severity
            : InvoiceDiscrepancySeverity.Medium;

    private static string SafeFileName(string fileName, string contentType)
    {
        var name = Path.GetFileName(fileName);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = $"invoice{InvoiceUploadRules.ExtensionFor(contentType)}";
        }

        return name.Length <= 200 ? name : name[..200];
    }
}
