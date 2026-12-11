using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Common;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Purchase order lifecycle and goods receipts. Money is copied from the selected
/// quotation, an issued order only changes through a recorded amendment, and every
/// receipt quantity is checked against what is still outstanding.
/// </summary>
public class PurchaseOrderService : IPurchaseOrderService
{
    private const string DefaultTerms =
        "Goods must match the agreed specification. Invoices are payable per the stated "
        + "payment terms after accepted delivery. Damaged or rejected units are returned at "
        + "the supplier's cost.";

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IEmailSender _emailSender;
    private readonly IPurchaseOrderDocumentGenerator _documentGenerator;
    private readonly IDepartmentBudgetService _budgetService;
    private readonly EmailOptions _emailOptions;

    public PurchaseOrderService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService,
        IEmailSender emailSender,
        IPurchaseOrderDocumentGenerator documentGenerator,
        IDepartmentBudgetService budgetService,
        IOptions<EmailOptions> emailOptions)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
        _emailSender = emailSender;
        _documentGenerator = documentGenerator;
        _budgetService = budgetService;
        _emailOptions = emailOptions.Value;
    }

    public async Task<PagedResult<PurchaseOrderSummaryDto>> GetPagedAsync(
        PurchaseOrderListQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<PurchaseOrder> orders = _dbContext.PurchaseOrders.AsNoTracking();

        if (!CanViewAll)
        {
            var accessible = await AccessibleRequestIdsAsync(userId, cancellationToken);
            orders = orders.Where(order => accessible.Contains(order.PurchaseRequestId));
        }

        if (query.RfqId is { } rfqId)
        {
            orders = orders.Where(order => order.RfqId == rfqId);
        }

        if (query.VendorId is { } vendorId)
        {
            orders = orders.Where(order => order.VendorId == vendorId);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ParseStatus(query.Status);
            orders = orders.Where(order => order.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var vendorIds = await _dbContext.Vendors
                .AsNoTracking()
                .Where(vendor => vendor.LegalName.Contains(search))
                .Select(vendor => vendor.Id)
                .ToListAsync(cancellationToken);

            orders = orders.Where(order =>
                order.PoNumber.Contains(search) || vendorIds.Contains(order.VendorId));
        }

        orders = query.SortDescending
            ? orders.OrderByDescending(order => order.CreatedAtUtc)
            : orders.OrderBy(order => order.CreatedAtUtc);

        var total = await orders.CountAsync(cancellationToken);
        var items = await orders
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var vendorIdsForPage = items.Select(order => order.VendorId).Distinct().ToList();
        var vendors = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIdsForPage.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var rfqIds = items.Select(order => order.RfqId).Distinct().ToList();
        var rfqNumbers = await _dbContext.Rfqs
            .AsNoTracking()
            .Where(rfq => rfqIds.Contains(rfq.Id))
            .ToDictionaryAsync(rfq => rfq.Id, rfq => rfq.RfqNumber, cancellationToken);

        return new PagedResult<PurchaseOrderSummaryDto>(
            items.Select(order => new PurchaseOrderSummaryDto(
                order.Id,
                order.PoNumber,
                order.RfqId,
                rfqNumbers.GetValueOrDefault(order.RfqId, string.Empty),
                order.VendorId,
                vendors.GetValueOrDefault(order.VendorId, "Unknown vendor"),
                order.CurrencyCode,
                order.IssueDate,
                order.ExpectedDeliveryDate,
                order.Status,
                order.GrandTotal,
                order.RevisionNumber,
                order.CreatedAtUtc)).ToList(),
            page,
            pageSize,
            total);
    }

    public async Task<PurchaseOrderDto> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: false, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);
        return await MapAsync(order, cancellationToken);
    }

    public async Task<PurchaseOrderDto> CreateAsync(
        CreatePurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();

        var rfq = await _dbContext.Rfqs
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == request.RfqId, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        var selection = await _dbContext.VendorSelections
            .AsNoTracking()
            .Where(item => item.RfqId == rfq.Id && item.SupersededAtUtc == null)
            .OrderByDescending(item => item.SelectedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new AppException(
                "Select a vendor quotation before creating a purchase order.", 409);

        var alreadyExists = await _dbContext.PurchaseOrders
            .AnyAsync(
                order => order.VendorSelectionId == selection.Id
                    && order.Status != PurchaseOrderStatus.Cancelled,
                cancellationToken);

        if (alreadyExists)
        {
            throw new AppException(
                "A purchase order already exists for the selected quotation.", 409);
        }

        var quotation = await _dbContext.Quotations
            .AsNoTracking()
            .Include(entity => entity.Items)
            .SingleOrDefaultAsync(entity => entity.Id == selection.SelectedQuotationId, cancellationToken)
            ?? throw new AppException("The selected quotation no longer exists.", 409);

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == selection.SelectedVendorId, cancellationToken)
            ?? throw new AppException("The selected vendor no longer exists.", 409);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var prefix = DocumentNumbering.BuildPrefix(PurchaseOrderNumbering.Prefix, today.Year);
        var numbers = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(order => order.PoNumber.StartsWith(prefix))
            .Select(order => order.PoNumber)
            .ToListAsync(cancellationToken);

        var expectedDelivery = request.ExpectedDeliveryDate
            ?? (quotation.DeliveryDays is { } days ? today.AddDays(days) : null);

        var order = new PurchaseOrder
        {
            PoNumber = PurchaseOrderNumbering.NextNumber(numbers, today.Year),
            PurchaseRequestId = rfq.PurchaseRequestId,
            RfqId = rfq.Id,
            VendorId = vendor.Id,
            VendorSelectionId = selection.Id,
            QuotationId = quotation.Id,
            IssueDate = today,
            ExpectedDeliveryDate = expectedDelivery,
            CurrencyCode = quotation.CurrencyCode,
            PaymentTerms = FirstNonEmpty(request.PaymentTerms, quotation.PaymentTerms),
            Subtotal = quotation.Subtotal,
            TaxTotal = quotation.TaxTotal,
            DiscountTotal = quotation.DiscountTotal,
            GrandTotal = quotation.GrandTotal,
            TermsAndConditions = FirstNonEmpty(request.TermsAndConditions, DefaultTerms),
            Notes = request.Notes?.Trim(),
            Status = PurchaseOrderStatus.Draft,
            CreatedByUserId = userId,
            RevisionNumber = 1,
            Items = quotation.Items
                .OrderBy(item => item.CreatedAtUtc)
                .Select(item => new PurchaseOrderItem
                {
                    Description = item.Description,
                    UnitOfMeasure = "Unit",
                    Quantity = item.Quantity,
                    UnitPrice = item.UnitPrice,
                    TaxRate = item.TaxRate,
                    Discount = item.Discount,
                    LineTotal = item.LineTotal,
                    SourceQuotationItemId = item.Id
                })
                .ToList()
        };

        if (!PurchaseOrderCalculator.LineTotalsMatchQuotation(order.Items, quotation.GrandTotal))
        {
            // The quotation itself is inconsistent; the persisted totals stay authoritative
            // and the discrepancy is recorded rather than silently "fixed".
            order.Notes = string.Join(
                " ",
                new[] { order.Notes, "Line items do not sum to the quoted grand total." }
                    .Where(value => !string.IsNullOrWhiteSpace(value)));
        }

        _dbContext.PurchaseOrders.Add(order);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.Created",
            order.Id,
            after: new
            {
                order.PoNumber,
                order.RfqId,
                order.VendorId,
                order.QuotationId,
                order.GrandTotal,
                order.CurrencyCode
            },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(order.Id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> SubmitAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (order.Status != PurchaseOrderStatus.Draft)
        {
            throw new AppException("Only a draft purchase order can be submitted.", 409);
        }

        await TransitionAsync(order, PurchaseOrderStatus.PendingApproval, userId, null, cancellationToken);
        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> ApproveAsync(
        Guid id,
        ApprovePurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.FinanceOfficer))
        {
            throw new AppException(
                "Only an administrator or finance officer can approve a purchase order.", 403);
        }

        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);

        if (order.Status != PurchaseOrderStatus.PendingApproval)
        {
            throw new AppException("Only a purchase order pending approval can be approved.", 409);
        }

        var now = DateTime.UtcNow;
        order.Status = PurchaseOrderStatus.Approved;
        order.ApprovedByUserId = userId;
        order.ApprovedAtUtc = now;
        order.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.Approved",
            order.Id,
            after: new { order.PoNumber, order.Status, Note = request.Note?.Trim() },
            reason: request.Note?.Trim(),
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> IssueAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (order.Status != PurchaseOrderStatus.Approved)
        {
            throw new AppException("Only an approved purchase order can be issued.", 409);
        }

        var departmentId = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(request => request.Id == order.PurchaseRequestId)
            .Select(request => request.DepartmentId)
            .SingleAsync(cancellationToken);

        await _budgetService.EnsureWithinBudgetAsync(
            departmentId,
            order.GrandTotal,
            order.CurrencyCode,
            order.IssueDate,
            $"Purchase order {order.PoNumber}",
            order.Id,
            cancellationToken);

        var now = DateTime.UtcNow;
        order.Status = PurchaseOrderStatus.Issued;
        order.IssuedAtUtc = now;
        order.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.Issued",
            order.Id,
            after: new { order.PoNumber, order.RevisionNumber, order.IssuedAtUtc },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> AmendAsync(
        Guid id,
        AmendPurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (!PurchaseOrderLifecycle.CanAmend(order.Status))
        {
            throw new AppException(
                $"A {order.Status} purchase order cannot be amended.", 409);
        }

        var before = Snapshot(order);
        var changes = new List<string>();

        if (request.ExpectedDeliveryDate != order.ExpectedDeliveryDate)
        {
            changes.Add(
                $"Expected delivery {FormatDate(order.ExpectedDeliveryDate)} → "
                + $"{FormatDate(request.ExpectedDeliveryDate)}");
            order.ExpectedDeliveryDate = request.ExpectedDeliveryDate;
        }

        var paymentTerms = request.PaymentTerms?.Trim();
        if (!string.Equals(paymentTerms, order.PaymentTerms, StringComparison.Ordinal))
        {
            changes.Add($"Payment terms {order.PaymentTerms ?? "not set"} → {paymentTerms ?? "not set"}");
            order.PaymentTerms = paymentTerms;
        }

        var terms = request.TermsAndConditions?.Trim();
        if (!string.Equals(terms, order.TermsAndConditions, StringComparison.Ordinal))
        {
            changes.Add("Terms and conditions updated");
            order.TermsAndConditions = terms;
        }

        var notes = request.Notes?.Trim();
        if (!string.Equals(notes, order.Notes, StringComparison.Ordinal))
        {
            changes.Add("Internal notes updated");
            order.Notes = notes;
        }

        if (changes.Count == 0)
        {
            throw new AppException("The amendment does not change anything.", 400);
        }

        var reason = request.Reason.Trim();
        var previousRevision = order.RevisionNumber;
        order.RevisionNumber = previousRevision + 1;
        order.UpdatedAtUtc = DateTime.UtcNow;

        _dbContext.PurchaseOrderRevisions.Add(new PurchaseOrderRevision
        {
            PurchaseOrderId = order.Id,
            RevisionNumber = previousRevision,
            Reason = reason,
            ChangeSummary = string.Join("; ", changes),
            SnapshotJson = before,
            ChangedByUserId = userId
        });

        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.Amended",
            order.Id,
            before: JsonSerializer.Deserialize<JsonElement>(before),
            after: new
            {
                order.PoNumber,
                RevisionNumber = order.RevisionNumber,
                Changes = changes
            },
            reason: reason,
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> CancelAsync(
        Guid id,
        CancelPurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (!PurchaseOrderLifecycle.CanCancel(order.Status))
        {
            throw new AppException($"A {order.Status} purchase order cannot be cancelled.", 409);
        }

        await TransitionAsync(
            order,
            PurchaseOrderStatus.Cancelled,
            userId,
            request.Reason?.Trim(),
            cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> CloseAsync(
        Guid id,
        ClosePurchaseOrderRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (!PurchaseOrderLifecycle.CanClose(order.Status))
        {
            throw new AppException(
                $"Only a fully received purchase order can be closed. This order is "
                + $"{order.Status.ToString().Replace('_', ' ').ToLowerInvariant()}.",
                409);
        }

        await TransitionAsync(
            order,
            PurchaseOrderStatus.Closed,
            userId,
            request.Note?.Trim(),
            cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> SendAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (!PurchaseOrderLifecycle.CanEmail(order.Status))
        {
            throw new AppException(
                "Approve and issue the purchase order before emailing it.", 409);
        }

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == order.VendorId, cancellationToken)
            ?? throw new AppException("The purchase order vendor no longer exists.", 409);

        var mode = _emailOptions.IsRealMode
            ? RfqCommunicationMode.Email
            : RfqCommunicationMode.Demo;

        var subject = $"Purchase Order {order.PoNumber}";
        var body = BuildEmailBody(order, vendor.LegalName);

        var communication = new PurchaseOrderCommunication
        {
            PurchaseOrderId = order.Id,
            Mode = mode,
            Status = RfqCommunicationStatus.Queued,
            Recipient = vendor.Email,
            Subject = subject,
            AttemptCount = 1
        };

        _dbContext.PurchaseOrderCommunications.Add(communication);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var pdf = await RenderPdfAsync(order, cancellationToken);
        var attachments = new[]
        {
            new EmailAttachment(pdf.FileName, "application/pdf", pdf.Bytes)
        };

        var result = await SendSafelyAsync(
            vendor.Email, vendor.LegalName, subject, body, attachments, cancellationToken);
        ApplyDeliveryResult(communication, result);
        order.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.Emailed",
            order.Id,
            after: new
            {
                order.PoNumber,
                Recipient = communication.Recipient,
                Mode = communication.Mode,
                communication.Status,
                communication.LastError
            },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderDto> RetryCommunicationAsync(
        Guid id,
        Guid communicationId,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: true, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        var communication = order.Communications
            .SingleOrDefault(item => item.Id == communicationId)
            ?? throw new AppException("Communication not found.", 404);

        if (communication.Status != RfqCommunicationStatus.Failed)
        {
            throw new AppException("Only failed communications can be retried.", 409);
        }

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == order.VendorId, cancellationToken);

        communication.AttemptCount += 1;
        communication.Status = RfqCommunicationStatus.Queued;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var pdf = await RenderPdfAsync(order, cancellationToken);

        var result = await SendSafelyAsync(
            communication.Recipient,
            vendor?.LegalName,
            communication.Subject,
            BuildEmailBody(order, vendor?.LegalName),
            [new EmailAttachment(pdf.FileName, "application/pdf", pdf.Bytes)],
            cancellationToken);

        ApplyDeliveryResult(communication, result);
        order.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "PurchaseOrder.EmailRetried",
            order.Id,
            after: new { order.PoNumber, communication.AttemptCount, communication.Status },
            cancellationToken: cancellationToken);

        return await MapAsync(await LoadAsync(id, tracking: false, cancellationToken), cancellationToken);
    }

    public async Task<PurchaseOrderPdfResult> GetPdfAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var order = await LoadAsync(id, tracking: false, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        var dto = await MapAsync(order, cancellationToken);
        var pdf = await RenderPdfAsync(order, cancellationToken);

        return new PurchaseOrderPdfResult(
            new MemoryStream(pdf.Bytes),
            "application/pdf",
            $"{dto.PoNumber}-rev{dto.RevisionNumber}.pdf");
    }

    public async Task<GoodsReceiptDto> CreateReceiptAsync(
        Guid purchaseOrderId,
        CreateGoodsReceiptRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();

        var order = await _dbContext.PurchaseOrders
            .Include(entity => entity.Items)
            .Include(entity => entity.Receipts)
                .ThenInclude(receipt => receipt.Lines)
            .SingleOrDefaultAsync(entity => entity.Id == purchaseOrderId, cancellationToken)
            ?? throw new AppException("Purchase order not found.", 404);

        await EnsureCanViewAsync(order, userId, cancellationToken);

        if (!PurchaseOrderLifecycle.CanReceive(order.Status))
        {
            throw new AppException(
                $"A {order.Status} purchase order cannot receive goods. Issue it first.", 409);
        }

        if (request.Lines.Count == 0)
        {
            throw new AppException("Record at least one receipt line.", 400);
        }

        var duplicate = request.Lines
            .GroupBy(line => line.PurchaseOrderItemId)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicate is not null)
        {
            throw new AppException("A receipt can only contain one line per ordered item.", 400);
        }

        var receivedDate = request.ReceivedDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var existingLines = order.Receipts.SelectMany(receipt => receipt.Lines).ToList();

        var receipt = new GoodsReceipt
        {
            ReceiptNumber = string.Empty,
            PurchaseOrderId = order.Id,
            ReceivedDate = receivedDate,
            ReceivedByUserId = userId,
            DeliveryReference = request.DeliveryReference?.Trim(),
            Notes = request.Notes?.Trim()
        };

        foreach (var line in request.Lines)
        {
            var orderedItem = order.Items.SingleOrDefault(item => item.Id == line.PurchaseOrderItemId)
                ?? throw new AppException("A receipt line references an unknown order line.", 400);

            var previouslyAccepted = PurchaseOrderCalculator.AcceptedFor(existingLines, orderedItem.Id);
            var input = new GoodsReceiptLineInput(
                orderedItem.Quantity,
                previouslyAccepted,
                line.ReceivedQuantity,
                line.DamagedQuantity,
                line.RejectedQuantity);

            var error = GoodsReceiptCalculator.Validate(input);
            if (error is not null)
            {
                throw new AppException($"{orderedItem.Description}: {error}", 400);
            }

            receipt.Lines.Add(new GoodsReceiptLine
            {
                PurchaseOrderItemId = orderedItem.Id,
                OrderedQuantity = orderedItem.Quantity,
                PreviouslyReceivedQuantity = previouslyAccepted,
                ReceivedQuantity = line.ReceivedQuantity,
                DamagedQuantity = line.DamagedQuantity,
                RejectedQuantity = line.RejectedQuantity,
                AcceptedQuantity = GoodsReceiptCalculator.Accepted(
                    line.ReceivedQuantity,
                    line.DamagedQuantity,
                    line.RejectedQuantity)
            });
        }

        var prefix = DocumentNumbering.BuildPrefix(GoodsReceiptNumbering.Prefix, receivedDate.Year);
        var numbers = await _dbContext.GoodsReceipts
            .AsNoTracking()
            .Where(entity => entity.ReceiptNumber.StartsWith(prefix))
            .Select(entity => entity.ReceiptNumber)
            .ToListAsync(cancellationToken);

        receipt.ReceiptNumber = GoodsReceiptNumbering.NextNumber(numbers, receivedDate.Year);

        _dbContext.GoodsReceipts.Add(receipt);
        await _dbContext.SaveChangesAsync(cancellationToken);

        // Recompute the order status from every accepted unit recorded so far. The new
        // receipt was just saved, so the earlier lines plus its lines are the full set.
        var allLines = existingLines.Concat(receipt.Lines).ToList();
        var acceptedTotal = order.Items.Sum(
            item => PurchaseOrderCalculator.AcceptedFor(allLines, item.Id));
        var orderedTotal = order.Items.Sum(item => item.Quantity);
        var newStatus = GoodsReceiptCalculator.StatusAfterReceipt(orderedTotal, acceptedTotal);
        var previousStatus = order.Status;

        order.Status = newStatus;
        order.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            "GoodsReceipt.Recorded",
            receipt.Id,
            after: new
            {
                receipt.ReceiptNumber,
                order.PoNumber,
                receipt.ReceivedDate,
                AcceptedTotal = acceptedTotal,
                OrderedTotal = orderedTotal,
                Lines = receipt.Lines.Select(line => new
                {
                    line.PurchaseOrderItemId,
                    line.OrderedQuantity,
                    line.PreviouslyReceivedQuantity,
                    line.ReceivedQuantity,
                    line.DamagedQuantity,
                    line.RejectedQuantity,
                    line.AcceptedQuantity
                })
            },
            cancellationToken: cancellationToken);

        if (previousStatus != newStatus)
        {
            await AuditAsync(
                userId,
                "PurchaseOrder.StatusChanged",
                order.Id,
                before: new { Status = previousStatus },
                after: new { Status = newStatus },
                cancellationToken: cancellationToken);
        }

        return await MapReceiptAsync(receipt, order, cancellationToken);
    }

    public async Task<GoodsReceiptDto> GetReceiptAsync(
        Guid receiptId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var receipt = await _dbContext.GoodsReceipts
            .AsNoTracking()
            .Include(entity => entity.Lines)
            .SingleOrDefaultAsync(entity => entity.Id == receiptId, cancellationToken)
            ?? throw new AppException("Goods receipt not found.", 404);

        var order = await LoadAsync(receipt.PurchaseOrderId, tracking: false, cancellationToken);
        await EnsureCanViewAsync(order, userId, cancellationToken);

        return await MapReceiptAsync(receipt, order, cancellationToken);
    }

    public async Task<PagedResult<GoodsReceiptDto>> GetReceiptsPagedAsync(
        GoodsReceiptListQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<PurchaseOrder> orders = _dbContext.PurchaseOrders.AsNoTracking();

        if (!CanViewAll)
        {
            var accessible = await AccessibleRequestIdsAsync(userId, cancellationToken);
            orders = orders.Where(order => accessible.Contains(order.PurchaseRequestId));
        }

        var orderIds = orders.Select(order => order.Id);
        IQueryable<GoodsReceipt> receipts = _dbContext.GoodsReceipts
            .AsNoTracking()
            .Include(receipt => receipt.Lines)
            .Where(receipt => orderIds.Contains(receipt.PurchaseOrderId));

        if (query.PurchaseOrderId is { } purchaseOrderId)
        {
            receipts = receipts.Where(receipt => receipt.PurchaseOrderId == purchaseOrderId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var matchingOrderIds = await orders
                .Where(order => order.PoNumber.Contains(term))
                .Select(order => order.Id)
                .ToListAsync(cancellationToken);

            receipts = receipts.Where(receipt =>
                receipt.ReceiptNumber.Contains(term)
                || matchingOrderIds.Contains(receipt.PurchaseOrderId));
        }

        var total = await receipts.CountAsync(cancellationToken);
        var items = await receipts
            .OrderByDescending(receipt => receipt.ReceivedDate)
            .ThenByDescending(receipt => receipt.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var pageOrderIds = items.Select(receipt => receipt.PurchaseOrderId).Distinct().ToList();
        var pageOrders = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Include(order => order.Items)
            .Where(order => pageOrderIds.Contains(order.Id))
            .ToDictionaryAsync(order => order.Id, cancellationToken);

        var receiverIds = items.Select(receipt => receipt.ReceivedByUserId).Distinct().ToList();
        var receiverNames = await _dbContext.Users
            .AsNoTracking()
            .Where(user => receiverIds.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = (user.FirstName + " " + user.LastName).Trim()
            })
            .ToDictionaryAsync(user => user.Id, user => user.Name, cancellationToken);

        var rows = items.Select(receipt =>
        {
            var order = pageOrders[receipt.PurchaseOrderId];
            var descriptions = order.Items.ToDictionary(item => item.Id, item => item.Description);
            return MapReceipt(
                receipt,
                order.PoNumber,
                receiverNames.GetValueOrDefault(receipt.ReceivedByUserId, "Unknown user"),
                descriptions);
        }).ToList();

        return new PagedResult<GoodsReceiptDto>(rows, page, pageSize, total);
    }

    // ---------------------------------------------------------------- helpers

    private async Task<PurchaseOrder> LoadAsync(
        Guid id,
        bool tracking,
        CancellationToken cancellationToken)
    {
        var query = _dbContext.PurchaseOrders
            .Include(entity => entity.Items)
            .Include(entity => entity.Revisions)
            .Include(entity => entity.Communications)
            .Include(entity => entity.Receipts)
                .ThenInclude(receipt => receipt.Lines)
            .AsQueryable();

        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            ?? throw new AppException("Purchase order not found.", 404);
    }

    private async Task TransitionAsync(
        PurchaseOrder order,
        PurchaseOrderStatus status,
        Guid userId,
        string? reason,
        CancellationToken cancellationToken)
    {
        var previous = order.Status;
        order.Status = status;
        order.UpdatedAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            userId,
            $"PurchaseOrder.{status}",
            order.Id,
            before: new { Status = previous },
            after: new { Status = status, order.PoNumber },
            reason: reason,
            cancellationToken: cancellationToken);
    }

    private static string Snapshot(PurchaseOrder order) =>
        JsonSerializer.Serialize(new
        {
            order.PoNumber,
            order.RevisionNumber,
            Status = order.Status.ToString(),
            order.ExpectedDeliveryDate,
            order.PaymentTerms,
            order.TermsAndConditions,
            order.Notes,
            order.Subtotal,
            order.TaxTotal,
            order.DiscountTotal,
            order.GrandTotal,
            Items = order.Items.Select(item => new
            {
                item.Description,
                item.Quantity,
                item.UnitPrice,
                item.LineTotal
            })
        });

    private async Task<PurchaseOrderDto> MapAsync(
        PurchaseOrder order,
        CancellationToken cancellationToken)
    {
        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == order.PurchaseRequestId)
            .Select(entity => new { entity.RequestNumber, entity.Title })
            .SingleOrDefaultAsync(cancellationToken);

        var rfqNumber = await _dbContext.Rfqs
            .AsNoTracking()
            .Where(entity => entity.Id == order.RfqId)
            .Select(entity => entity.RfqNumber)
            .SingleOrDefaultAsync(cancellationToken) ?? string.Empty;

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .Where(entity => entity.Id == order.VendorId)
            .Select(entity => new
            {
                entity.VendorCode,
                entity.LegalName,
                entity.Email,
                entity.Address
            })
            .SingleOrDefaultAsync(cancellationToken);

        var userIds = order.Revisions.Select(revision => revision.ChangedByUserId)
            .Append(order.CreatedByUserId)
            .Concat(order.Receipts.Select(receipt => receipt.ReceivedByUserId))
            .Concat(order.ApprovedByUserId is { } approver ? new[] { approver } : [])
            .Distinct()
            .ToList();

        var userNames = await _dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(
                user => user.Id,
                user => (user.FirstName + " " + user.LastName).Trim(),
                cancellationToken);

        var acceptedByItem = order.Receipts
            .SelectMany(receipt => receipt.Lines)
            .GroupBy(line => line.PurchaseOrderItemId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.AcceptedQuantity));

        var itemDescriptions = order.Items
            .ToDictionary(item => item.Id, item => item.Description);

        var items = order.Items
            .OrderBy(item => item.CreatedAtUtc)
            .Select(item =>
            {
                var received = acceptedByItem.GetValueOrDefault(item.Id);

                return new PurchaseOrderItemDto(
                    item.Id,
                    item.Description,
                    item.UnitOfMeasure,
                    item.Quantity,
                    item.UnitPrice,
                    item.TaxRate,
                    item.Discount,
                    item.LineTotal,
                    received,
                    Math.Max(0, item.Quantity - received));
            })
            .ToList();

        return new PurchaseOrderDto(
            order.Id,
            order.PoNumber,
            order.PurchaseRequestId,
            request?.RequestNumber ?? string.Empty,
            request?.Title ?? string.Empty,
            order.RfqId,
            rfqNumber,
            order.VendorId,
            vendor?.VendorCode ?? string.Empty,
            vendor?.LegalName ?? "Unknown vendor",
            vendor?.Email ?? string.Empty,
            vendor?.Address,
            order.VendorSelectionId,
            order.QuotationId,
            order.IssueDate,
            order.ExpectedDeliveryDate,
            order.CurrencyCode,
            order.PaymentTerms,
            order.Subtotal,
            order.TaxTotal,
            order.DiscountTotal,
            order.GrandTotal,
            order.TermsAndConditions,
            order.Notes,
            order.Status,
            order.RevisionNumber,
            userNames.GetValueOrDefault(order.CreatedByUserId, "Unknown user"),
            order.ApprovedByUserId is { } approvedBy
                ? userNames.GetValueOrDefault(approvedBy, "Unknown user")
                : null,
            order.ApprovedAtUtc,
            order.IssuedAtUtc,
            order.CreatedAtUtc,
            items,
            order.Revisions
                .OrderByDescending(revision => revision.RevisionNumber)
                .Select(revision => new PurchaseOrderRevisionDto(
                    revision.Id,
                    revision.RevisionNumber,
                    revision.Reason,
                    revision.ChangeSummary,
                    userNames.GetValueOrDefault(revision.ChangedByUserId, "Unknown user"),
                    revision.CreatedAtUtc))
                .ToList(),
            order.Communications
                .OrderByDescending(communication => communication.CreatedAtUtc)
                .Select(communication => new PurchaseOrderCommunicationDto(
                    communication.Id,
                    communication.Mode,
                    communication.Status,
                    communication.Recipient,
                    communication.Subject,
                    communication.AttemptCount,
                    communication.LastError,
                    communication.CreatedAtUtc,
                    communication.SentAtUtc))
                .ToList(),
            order.Receipts
                .OrderByDescending(receipt => receipt.CreatedAtUtc)
                .Select(receipt => MapReceipt(
                    receipt,
                    order.PoNumber,
                    userNames.GetValueOrDefault(receipt.ReceivedByUserId, "Unknown user"),
                    itemDescriptions))
                .ToList());
    }

    private async Task<GoodsReceiptDto> MapReceiptAsync(
        GoodsReceipt receipt,
        PurchaseOrder order,
        CancellationToken cancellationToken)
    {
        var receiverName = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == receipt.ReceivedByUserId)
            .Select(user => (user.FirstName + " " + user.LastName).Trim())
            .SingleOrDefaultAsync(cancellationToken) ?? "Unknown user";

        var descriptions = order.Items.ToDictionary(item => item.Id, item => item.Description);

        return MapReceipt(receipt, order.PoNumber, receiverName, descriptions);
    }

    private static GoodsReceiptDto MapReceipt(
        GoodsReceipt receipt,
        string poNumber,
        string receiverName,
        IReadOnlyDictionary<Guid, string> itemDescriptions) =>
        new(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.PurchaseOrderId,
            poNumber,
            receipt.ReceivedDate,
            receiverName,
            receipt.DeliveryReference,
            receipt.Notes,
            receipt.CreatedAtUtc,
            receipt.Lines
                .Select(line => new GoodsReceiptLineDto(
                    line.Id,
                    line.PurchaseOrderItemId,
                    itemDescriptions.GetValueOrDefault(line.PurchaseOrderItemId, string.Empty),
                    line.OrderedQuantity,
                    line.PreviouslyReceivedQuantity,
                    line.ReceivedQuantity,
                    line.DamagedQuantity,
                    line.RejectedQuantity,
                    line.AcceptedQuantity))
                .ToList());

    private async Task EnsureCanViewAsync(
        PurchaseOrder order,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (CanViewAll)
        {
            return;
        }

        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == order.PurchaseRequestId)
            .Select(entity => new { entity.RequesterId, entity.DepartmentId })
            .SingleOrDefaultAsync(cancellationToken);

        if (request is null)
        {
            throw new AppException("The source purchase request no longer exists.", 404);
        }

        if (request.RequesterId == userId)
        {
            return;
        }

        if (_currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            var departmentId = await _dbContext.Users
                .AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.DepartmentId)
                .SingleOrDefaultAsync(cancellationToken);

            if (departmentId is not null && departmentId == request.DepartmentId)
            {
                return;
            }
        }

        throw new AppException("You do not have access to this purchase order.", 403);
    }

    private async Task<HashSet<Guid>> AccessibleRequestIdsAsync(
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

        return (await _dbContext.PurchaseRequests
                .AsNoTracking()
                .Where(request => request.RequesterId == userId
                    || (departmentId != null && request.DepartmentId == departmentId))
                .Select(request => request.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    private void EnsureCanWrite()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.ProcurementOfficer))
        {
            throw new AppException(
                "Only an administrator or procurement officer can manage purchase orders.",
                403);
        }
    }

    private static void ApplyDeliveryResult(
        PurchaseOrderCommunication communication,
        EmailSendResult result)
    {
        communication.ProviderMessageId = result.ProviderMessageId;

        if (result.Delivered)
        {
            communication.Status = RfqCommunicationStatus.Sent;
            communication.SentAtUtc = DateTime.UtcNow;
            communication.LastError = null;
        }
        else if (result.Error is not null)
        {
            communication.Status = RfqCommunicationStatus.Failed;
            communication.LastError = Truncate(result.Error, 1000);
        }
        else
        {
            communication.Status = RfqCommunicationStatus.Simulated;
            communication.SentAtUtc = DateTime.UtcNow;
            communication.LastError = null;
        }
    }

    /// <summary>Renders the corporate PDF for an order, for download or email attachment.</summary>
    private async Task<(byte[] Bytes, string FileName)> RenderPdfAsync(
        PurchaseOrder order,
        CancellationToken cancellationToken)
    {
        var dto = await MapAsync(order, cancellationToken);
        var bytes = await _documentGenerator.GenerateAsync(
            new PurchaseOrderDocumentContext(
                dto.PoNumber,
                dto.RevisionNumber,
                dto.RfqNumber,
                dto.RequestNumber,
                dto.RequestTitle,
                dto.VendorName,
                dto.VendorCode,
                dto.VendorEmail,
                dto.VendorAddress,
                dto.CurrencyCode,
                dto.IssueDate,
                dto.ExpectedDeliveryDate,
                dto.PaymentTerms,
                dto.TermsAndConditions,
                dto.Status.ToString(),
                dto.CreatedByName,
                dto.Items,
                dto.Subtotal,
                dto.TaxTotal,
                dto.DiscountTotal,
                dto.GrandTotal),
            cancellationToken);

        return (bytes, $"PO-{dto.PoNumber}.pdf");
    }

    private static string BuildEmailBody(PurchaseOrder order, string? vendorName)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.IsNullOrWhiteSpace(vendorName) ? "Hello," : $"Dear {vendorName},");
        builder.AppendLine();
        builder.AppendLine($"Please supply the following against purchase order {order.PoNumber}.");
        builder.AppendLine();
        builder.AppendLine($"Issue date: {order.IssueDate:yyyy-MM-dd}");
        builder.AppendLine($"Expected delivery: {FormatDate(order.ExpectedDeliveryDate)}");
        builder.AppendLine($"Currency: {order.CurrencyCode}");
        builder.AppendLine($"Payment terms: {order.PaymentTerms ?? "not stated"}");
        builder.AppendLine();
        builder.AppendLine("Order lines:");

        var index = 1;
        foreach (var item in order.Items.OrderBy(item => item.CreatedAtUtc))
        {
            builder.AppendLine(
                $"  {index++}. {item.Description} — {item.Quantity:0.###} {item.UnitOfMeasure} "
                + $"at {item.UnitPrice:0.##} {order.CurrencyCode} = "
                + $"{item.LineTotal:0.##} {order.CurrencyCode}");
        }

        builder.AppendLine();
        builder.AppendLine($"Subtotal: {order.Subtotal:0.##} {order.CurrencyCode}");
        builder.AppendLine($"Tax: {order.TaxTotal:0.##} {order.CurrencyCode}");
        builder.AppendLine($"Discount: {order.DiscountTotal:0.##} {order.CurrencyCode}");
        builder.AppendLine($"Grand total: {order.GrandTotal:0.##} {order.CurrencyCode}");

        if (!string.IsNullOrWhiteSpace(order.TermsAndConditions))
        {
            builder.AppendLine();
            builder.AppendLine("Terms and conditions:");
            builder.AppendLine(order.TermsAndConditions.Trim());
        }

        builder.AppendLine();
        builder.AppendLine("Thank you,");
        builder.AppendLine("Procurement Team");

        return builder.ToString();
    }

    private async Task<EmailSendResult> SendSafelyAsync(
        string toAddress,
        string? toName,
        string subject,
        string body,
        IReadOnlyList<EmailAttachment>? attachments,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _emailSender.SendAsync(
                new EmailEnvelope(toAddress, toName, subject, body, attachments),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new EmailSendResult(false, null, exception.Message);
        }
    }

    private async Task AuditAsync(
        Guid userId,
        string action,
        Guid entityId,
        object? before = null,
        object? after = null,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        await _auditService.RecordAsync(new AuditRecord(
            userId,
            action,
            nameof(PurchaseOrder),
            entityId,
            BeforeJson: before is null ? null : JsonSerializer.Serialize(before),
            AfterJson: after is null ? null : JsonSerializer.Serialize(after),
            Reason: reason), cancellationToken);
    }

    private bool CanViewAll =>
        _currentUser.IsInRole(RoleNames.Admin)
        || _currentUser.IsInRole(RoleNames.ProcurementOfficer)
        || _currentUser.IsInRole(RoleNames.FinanceOfficer);

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user was not found.", 401);

    private static PurchaseOrderStatus ParseStatus(string status)
    {
        try
        {
            return EnumWire.FromWire<PurchaseOrderStatus>(status);
        }
        catch (ArgumentException)
        {
            throw new AppException($"Unknown purchase order status '{status}'.");
        }
    }

    private static string? FirstNonEmpty(string? first, string? second) =>
        string.IsNullOrWhiteSpace(first) ? second : first.Trim();

    private static string FormatDate(DateOnly? date) =>
        date is { } value ? value.ToString("yyyy-MM-dd") : "not set";

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
