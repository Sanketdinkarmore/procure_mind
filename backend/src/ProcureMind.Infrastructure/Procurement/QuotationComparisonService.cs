using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Deterministic comparison, AI recommendation orchestration and the explicit,
/// audited vendor selection. Monetary values always come from persisted quotations.
/// </summary>
public class QuotationComparisonService : IQuotationComparisonService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IQuotationComparisonQueue _queue;

    public QuotationComparisonService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService,
        IQuotationComparisonQueue queue)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
        _queue = queue;
    }

    public async Task<RfqComparisonDto> GetComparisonAsync(
        Guid rfqId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await LoadRfqAsync(rfqId, cancellationToken);
        await EnsureCanViewAsync(rfq, userId, cancellationToken);

        var evaluation = await QuotationComparisonData.EvaluateAsync(_dbContext, rfq, cancellationToken);

        var selection = await _dbContext.VendorSelections
            .AsNoTracking()
            .Where(item => item.RfqId == rfqId && item.SupersededAtUtc == null)
            .OrderByDescending(item => item.SelectedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var recommendation = await _dbContext.AiRecommendations
            .AsNoTracking()
            .Where(item => item.RfqId == rfqId)
            .OrderByDescending(item => item.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        return new RfqComparisonDto(
            rfq.Id,
            rfq.RfqNumber,
            rfq.Status,
            rfq.CurrencyCode,
            rfq.ClosingDate,
            evaluation.Quotations.Select(MapColumn).ToList(),
            evaluation.Items,
            evaluation.MissingInformation,
            evaluation.DeterministicRecommendationQuotationId,
            evaluation.DeterministicRecommendationBasis,
            selection is null ? null : (await MapSelectionsAsync([selection], cancellationToken))[0],
            recommendation is null ? null : MapRecommendation(recommendation));
    }

    public async Task<AiRecommendationDto> RequestRecommendationAsync(
        Guid rfqId,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();

        var rfq = await LoadRfqAsync(rfqId, cancellationToken);
        await EnsureCanViewAsync(rfq, userId, cancellationToken);

        if (rfq.Status == RfqStatus.Cancelled)
        {
            throw new AppException("A cancelled RFQ cannot be evaluated.", 409);
        }

        var quotationCount = await _dbContext.Quotations
            .CountAsync(quotation => quotation.RfqId == rfqId, cancellationToken);

        if (quotationCount == 0)
        {
            throw new AppException("Record at least one quotation before requesting a recommendation.", 409);
        }

        var recommendation = new AiRecommendation
        {
            RfqId = rfqId,
            Status = AiRecommendationStatus.Pending,
            PromptVersion = QuotationComparisonPrompt.Version,
            GeneratedByUserId = userId
        };

        _dbContext.AiRecommendations.Add(recommendation);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _queue.EnqueueAsync(recommendation.Id, cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.AiRecommendationRequested",
            nameof(AiRecommendation),
            recommendation.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                rfqId,
                QuotationCount = quotationCount,
                PromptVersion = recommendation.PromptVersion
            })), cancellationToken);

        return MapRecommendation(recommendation);
    }

    public async Task<VendorSelectionDto> SelectVendorAsync(
        Guid rfqId,
        SelectVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureCanWrite();
        var userId = RequireUserId();

        var rfq = await _dbContext.Rfqs
            .SingleOrDefaultAsync(entity => entity.Id == rfqId, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        await EnsureCanViewAsync(rfq, userId, cancellationToken);

        if (rfq.Status is RfqStatus.Draft)
        {
            throw new AppException("Issue the RFQ before recording a vendor selection.", 409);
        }

        if (rfq.Status is RfqStatus.Cancelled or RfqStatus.Closed)
        {
            throw new AppException($"A {rfq.Status} RFQ cannot record a new selection.", 409);
        }

        var quotation = await _dbContext.Quotations
            .SingleOrDefaultAsync(
                entity => entity.Id == request.QuotationId && entity.RfqId == rfqId,
                cancellationToken)
            ?? throw new AppException("That quotation does not belong to this RFQ.", 404);

        if (quotation.Status == QuotationStatus.Withdrawn)
        {
            throw new AppException("A withdrawn quotation cannot be selected.", 409);
        }

        var vendor = await _dbContext.Vendors
            .SingleOrDefaultAsync(entity => entity.Id == quotation.VendorId, cancellationToken)
            ?? throw new AppException("The quotation's vendor no longer exists.", 409);

        if (request.AiRecommendationId is { } recommendationId)
        {
            var belongs = await _dbContext.AiRecommendations
                .AnyAsync(item => item.Id == recommendationId && item.RfqId == rfqId, cancellationToken);

            if (!belongs)
            {
                throw new AppException("That AI recommendation does not belong to this RFQ.", 400);
            }
        }

        var now = DateTime.UtcNow;
        var reason = request.DecisionReason.Trim();

        var previous = await _dbContext.VendorSelections
            .Where(item => item.RfqId == rfqId && item.SupersededAtUtc == null)
            .OrderByDescending(item => item.SelectedAtUtc)
            .ToListAsync(cancellationToken);

        var previousQuotationIds = previous
            .Select(item => item.SelectedQuotationId)
            .ToList();

        var previousQuotations = await _dbContext.Quotations
            .Where(item => previousQuotationIds.Contains(item.Id))
            .ToListAsync(cancellationToken);

        foreach (var selection in previous)
        {
            selection.SupersededAtUtc = now;

            var supersededQuotation = previousQuotations
                .FirstOrDefault(item => item.Id == selection.SelectedQuotationId);

            if (supersededQuotation is not null
                && supersededQuotation.Status == QuotationStatus.Selected)
            {
                supersededQuotation.Status = QuotationStatus.UnderEvaluation;
            }
        }

        var selected = new VendorSelection
        {
            RfqId = rfqId,
            SelectedQuotationId = quotation.Id,
            SelectedVendorId = vendor.Id,
            SelectedByUserId = userId,
            DecisionReason = reason,
            AiRecommendationId = request.AiRecommendationId,
            SelectedAtUtc = now
        };

        _dbContext.VendorSelections.Add(selected);
        quotation.Status = QuotationStatus.Selected;

        if (rfq.Status is RfqStatus.Issued or RfqStatus.ResponsesReceived)
        {
            rfq.Status = RfqStatus.UnderEvaluation;
        }

        rfq.UpdatedAtUtc = now;
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.VendorSelected",
            nameof(VendorSelection),
            selected.Id,
            BeforeJson: previous.Count == 0
                ? null
                : JsonSerializer.Serialize(new
                {
                    SupersededSelectionIds = previous.Select(item => item.Id)
                }),
            AfterJson: JsonSerializer.Serialize(new
            {
                selected.RfqId,
                selected.SelectedQuotationId,
                selected.SelectedVendorId,
                VendorName = vendor.LegalName,
                quotation.GrandTotal,
                quotation.CurrencyCode,
                selected.AiRecommendationId,
                selected.SelectedAtUtc
            }),
            Reason: reason), cancellationToken);

        return (await MapSelectionsAsync([selected], cancellationToken))[0];
    }

    public async Task<IReadOnlyList<VendorSelectionDto>> GetSelectionsAsync(
        Guid rfqId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await LoadRfqAsync(rfqId, cancellationToken);
        await EnsureCanViewAsync(rfq, userId, cancellationToken);

        var selections = await _dbContext.VendorSelections
            .AsNoTracking()
            .Where(item => item.RfqId == rfqId)
            .OrderByDescending(item => item.SelectedAtUtc)
            .ToListAsync(cancellationToken);

        return await MapSelectionsAsync(selections, cancellationToken);
    }

    private async Task<Rfq> LoadRfqAsync(Guid rfqId, CancellationToken cancellationToken) =>
        await _dbContext.Rfqs
            .AsNoTracking()
            .Include(entity => entity.Items)
            .Include(entity => entity.Vendors)
            .SingleOrDefaultAsync(entity => entity.Id == rfqId, cancellationToken)
        ?? throw new AppException("RFQ not found.", 404);

    private async Task EnsureCanViewAsync(Rfq rfq, Guid userId, CancellationToken cancellationToken)
    {
        if (_currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.ProcurementOfficer)
            || _currentUser.IsInRole(RoleNames.FinanceOfficer))
        {
            return;
        }

        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == rfq.PurchaseRequestId)
            .Select(entity => new { entity.RequesterId, entity.DepartmentId })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new AppException("The source purchase request no longer exists.", 404);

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

        throw new AppException("You do not have access to this RFQ.", 403);
    }

    private void EnsureCanWrite()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin)
            && !_currentUser.IsInRole(RoleNames.ProcurementOfficer))
        {
            throw new AppException(
                "Only an administrator or procurement officer can record a vendor selection.",
                403);
        }
    }

    /// <summary>Maps selections with two lookups in total instead of a query per row.</summary>
    private async Task<IReadOnlyList<VendorSelectionDto>> MapSelectionsAsync(
        IReadOnlyList<VendorSelection> selections,
        CancellationToken cancellationToken)
    {
        if (selections.Count == 0)
        {
            return [];
        }

        var vendorIds = selections.Select(item => item.SelectedVendorId).Distinct().ToList();
        var userIds = selections.Select(item => item.SelectedByUserId).Distinct().ToList();

        var vendorNames = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var userNames = await _dbContext.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(
                user => user.Id,
                user => (user.FirstName + " " + user.LastName).Trim(),
                cancellationToken);

        return selections
            .Select(selection => new VendorSelectionDto(
                selection.Id,
                selection.RfqId,
                selection.SelectedQuotationId,
                selection.SelectedVendorId,
                vendorNames.GetValueOrDefault(selection.SelectedVendorId, "Unknown vendor"),
                userNames.GetValueOrDefault(selection.SelectedByUserId, "Unknown user"),
                selection.DecisionReason,
                selection.AiRecommendationId,
                selection.SelectedAtUtc,
                selection.SupersededAtUtc))
            .ToList();
    }

    private static ComparisonQuotationColumnDto MapColumn(ComparisonQuotationEvaluation evaluation) =>
        new(
            evaluation.QuotationId,
            evaluation.VendorId,
            evaluation.VendorCode,
            evaluation.VendorName,
            evaluation.CurrencyCode,
            evaluation.Subtotal,
            evaluation.TaxTotal,
            evaluation.DiscountTotal,
            evaluation.GrandTotal,
            evaluation.CalculatedItemTotal,
            evaluation.DeliveryDays,
            evaluation.WarrantyMonths,
            evaluation.PaymentTerms,
            evaluation.ExpiryDate,
            evaluation.IsExpired,
            evaluation.IsComplete,
            evaluation.IsComparable,
            evaluation.Rank,
            evaluation.IsCheapest,
            evaluation.MissingInformation,
            evaluation.Warnings);

    private static AiRecommendationDto MapRecommendation(AiRecommendation recommendation) =>
        new(
            recommendation.Id,
            recommendation.RfqId,
            recommendation.Status,
            recommendation.Provider,
            recommendation.Model,
            recommendation.PromptVersion,
            recommendation.ErrorMessage,
            recommendation.InputTokens,
            recommendation.OutputTokens,
            recommendation.CreatedAtUtc,
            recommendation.CompletedAtUtc,
            ParseRecommendation(recommendation.RecommendationJson));

    private static AiRecommendationContentDto? ParseRecommendation(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<AiRecommendationContentDto>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user was not found.", 401);
}
