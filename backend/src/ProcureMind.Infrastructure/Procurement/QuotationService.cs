using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Common;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public class QuotationService : IQuotationService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;

    public QuotationService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<QuotationDto> CreateAsync(
        Guid rfqId,
        CreateQuotationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        await EnsureCanViewRfqAsync(rfqId, cancellationToken);

        var rfq = await _dbContext.Rfqs
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == rfqId, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        var vendor = await _dbContext.Vendors
            .SingleOrDefaultAsync(entity => entity.Id == request.VendorId, cancellationToken)
            ?? throw new AppException("Vendor not found.", 404);

        var invited = await _dbContext.RfqVendors
            .AnyAsync(entity => entity.RfqId == rfqId && entity.VendorId == request.VendorId, cancellationToken);
        if (!invited)
        {
            throw new AppException("That vendor is not invited to this RFQ.", 409);
        }

        var currency = string.IsNullOrWhiteSpace(request.CurrencyCode)
            ? rfq.CurrencyCode
            : request.CurrencyCode.Trim().ToUpperInvariant();

        var quotation = new Quotation
        {
            RfqId = rfqId,
            VendorId = request.VendorId,
            QuotationNumber = TrimToNull(request.QuotationNumber),
            QuotationDate = request.QuotationDate,
            ExpiryDate = request.ExpiryDate,
            CurrencyCode = currency,
            DeliveryDays = request.DeliveryDays,
            WarrantyMonths = request.WarrantyMonths,
            PaymentTerms = TrimToNull(request.PaymentTerms),
            Status = QuotationStatus.Received
        };

        var items = request.Items ?? [];

        foreach (var itemRequest in items)
        {
            var finalLineTotal = QuotationCalculator.CalculateLineTotal(
                itemRequest.Quantity,
                itemRequest.UnitPrice,
                itemRequest.TaxRate,
                itemRequest.Discount);

            var item = new QuotationItem
            {
                QuotationId = quotation.Id,
                Description = itemRequest.Description.Trim(),
                Quantity = itemRequest.Quantity,
                UnitPrice = itemRequest.UnitPrice,
                TaxRate = itemRequest.TaxRate,
                Discount = itemRequest.Discount,
                LineTotal = finalLineTotal,
                MatchedPurchaseRequestItemId = itemRequest.MatchedPurchaseRequestItemId
            };

            quotation.Items.Add(item);
            _dbContext.QuotationItems.Add(item);
        }

        var totals = QuotationCalculator.CalculateTotals(items);
        quotation.Subtotal = request.Subtotal ?? totals.Subtotal;
        quotation.TaxTotal = request.TaxTotal ?? totals.TaxTotal;
        quotation.DiscountTotal = request.DiscountTotal ?? totals.DiscountTotal;
        quotation.GrandTotal = request.GrandTotal
            ?? QuotationCalculator.CalculateGrandTotal(
                quotation.Subtotal,
                quotation.TaxTotal,
                quotation.DiscountTotal);

        _dbContext.Quotations.Add(quotation);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Quotation.Created",
            nameof(Quotation),
            quotation.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                quotation.RfqId,
                quotation.VendorId,
                vendor.VendorCode,
                vendor.LegalName,
                quotation.QuotationNumber,
                quotation.GrandTotal,
                quotation.CurrencyCode,
                ItemCount = quotation.Items.Count
            })), cancellationToken);

        return await MapDetailAsync(quotation.Id, cancellationToken);
    }

    public async Task<PagedResult<QuotationSummaryDto>> GetByRfqAsync(
        Guid rfqId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();

        await EnsureCanViewRfqAsync(rfqId, cancellationToken);

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var rfqExists = await _dbContext.Rfqs.AnyAsync(entity => entity.Id == rfqId, cancellationToken);
        if (!rfqExists)
        {
            throw new AppException("RFQ not found.", 404);
        }

        var joined = from quotation in _dbContext.Quotations.AsNoTracking()
                     where quotation.RfqId == rfqId
                     join vendor in _dbContext.Vendors on quotation.VendorId equals vendor.Id
                     orderby quotation.CreatedAtUtc descending
                     select new QuotationSummaryDto(
                         quotation.Id,
                         quotation.RfqId,
                         quotation.VendorId,
                         vendor.VendorCode,
                         vendor.LegalName,
                         quotation.QuotationNumber,
                         quotation.QuotationDate,
                         quotation.ExpiryDate,
                         quotation.CurrencyCode,
                         quotation.Subtotal,
                         quotation.TaxTotal,
                         quotation.DiscountTotal,
                         quotation.GrandTotal,
                         quotation.DeliveryDays,
                         quotation.WarrantyMonths,
                         quotation.PaymentTerms,
                         quotation.Status,
                         quotation.CreatedAtUtc);

        var totalCount = await joined.CountAsync(cancellationToken);
        var items = await joined
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<QuotationSummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task<QuotationDto> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();

        var quotation = await _dbContext.Quotations
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            ?? throw new AppException("Quotation not found.", 404);

        await EnsureCanViewRfqAsync(quotation.RfqId, cancellationToken);

        return await MapDetailAsync(id, cancellationToken);
    }

    private async Task<QuotationDto> MapDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var quotation = await _dbContext.Quotations
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == id, cancellationToken)
            ?? throw new AppException("Quotation not found.", 404);

        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == quotation.VendorId, cancellationToken);

        var items = await _dbContext.QuotationItems
            .AsNoTracking()
            .Where(entity => entity.QuotationId == quotation.Id)
            .OrderBy(entity => entity.CreatedAtUtc)
            .Select(entity => new QuotationItemDto(
                entity.Id,
                entity.Description,
                entity.Quantity,
                entity.UnitPrice,
                entity.TaxRate,
                entity.Discount,
                entity.LineTotal,
                entity.MatchedPurchaseRequestItemId))
            .ToListAsync(cancellationToken);

        return new QuotationDto(
            quotation.Id,
            quotation.RfqId,
            quotation.VendorId,
            vendor?.VendorCode ?? string.Empty,
            vendor?.LegalName ?? "Unknown vendor",
            quotation.QuotationNumber,
            quotation.QuotationDate,
            quotation.ExpiryDate,
            quotation.CurrencyCode,
            quotation.Subtotal,
            quotation.TaxTotal,
            quotation.DiscountTotal,
            quotation.GrandTotal,
            quotation.DeliveryDays,
            quotation.WarrantyMonths,
            quotation.PaymentTerms,
            quotation.Status,
            quotation.CreatedAtUtc,
            items);
    }

    private static readonly string[] GlobalReadRoles =
    [
        RoleNames.Admin,
        RoleNames.ProcurementOfficer,
        RoleNames.FinanceOfficer
    ];

    private bool CanViewAll => GlobalReadRoles.Any(_currentUser.IsInRole);

    private bool IsDepartmentManager => _currentUser.IsInRole(RoleNames.DepartmentManager);

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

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

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            throw new AppException("Could not save the quotation.", 409);
        }
    }
}