using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public sealed class AssistantService : IAssistantService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public AssistantService(ProcureMindDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<AssistantResponse> AskAsync(
        string question,
        CancellationToken cancellationToken = default)
    {
        var normalized = (question ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized.Length == 0)
        {
            return Unsupported(
                "Ask a question about spending, vendors, discrepancies, approvals, invoices or purchase orders.");
        }

        // Specific intents are checked before broader ones so "vendor discrepancies"
        // answers with discrepancies instead of the vendor summary.
        if (normalized.Contains("discrepanc"))
        {
            return await DiscrepanciesAsync(cancellationToken);
        }

        // Vendor questions often mention spending, so vendors win over the spend words.
        if (normalized.Contains("vendor") || normalized.Contains("supplier"))
        {
            return await VendorPerformanceAsync(cancellationToken);
        }

        // Spending is checked before approvals because "spending" contains "pending".
        if (normalized.Contains("spend")
            || normalized.Contains("spent")
            || normalized.Contains("cost")
            || normalized.Contains("budget"))
        {
            return await SpendingAsync(cancellationToken);
        }

        if (normalized.Contains("approval")
            || normalized.Contains("approve")
            || normalized.Contains("pending")
            || normalized.Contains("awaiting"))
        {
            return await PendingApprovalsAsync(cancellationToken);
        }

        if (normalized.Contains("invoice"))
        {
            return await InvoiceStatusAsync(cancellationToken);
        }

        if (normalized.Contains("purchase order")
            || normalized.Contains("purchase-order")
            || normalized.Contains("po status"))
        {
            return await PurchaseOrderStatusAsync(cancellationToken);
        }

        return Unsupported(
            "I can answer questions about spending, vendor performance, discrepancies, pending approvals, "
            + "invoices and purchase orders. Please rephrase your question.");
    }

    private static AssistantResponse Unsupported(string answer) =>
        new("unsupported", answer, null);

    /// <summary>Admins, procurement officers and finance officers see the whole organisation.</summary>
    private bool CanViewAll =>
        _currentUser.IsInRole(RoleNames.Admin)
        || _currentUser.IsInRole(RoleNames.ProcurementOfficer)
        || _currentUser.IsInRole(RoleNames.FinanceOfficer);

    private string ScopeNote =>
        CanViewAll ? string.Empty : " This answer is limited to the requests you can access.";

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Sign in to continue.", 401);

    /// <summary>
    /// Returns null for organisation-wide readers. Otherwise returns the purchase orders
    /// reachable from the caller's own requests (and their department's requests when they
    /// are a department manager), matching the invoice and purchase order services.
    /// </summary>
    private async Task<HashSet<Guid>?> AccessiblePurchaseOrderIdsAsync(
        CancellationToken cancellationToken)
    {
        if (CanViewAll)
        {
            return null;
        }

        var userId = RequireUserId();

        Guid? departmentId = null;
        if (_currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            departmentId = await _dbContext.Users.AsNoTracking()
                .Where(user => user.Id == userId)
                .Select(user => user.DepartmentId)
                .SingleOrDefaultAsync(cancellationToken);
        }

        var requestIds = await _dbContext.PurchaseRequests.AsNoTracking()
            .Where(request => request.RequesterId == userId
                || (departmentId != null && request.DepartmentId == departmentId))
            .Select(request => request.Id)
            .ToListAsync(cancellationToken);

        return (await _dbContext.PurchaseOrders.AsNoTracking()
                .Where(order => requestIds.Contains(order.PurchaseRequestId))
                .Select(order => order.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();
    }

    private static IQueryable<PurchaseOrder> ScopeOrders(
        IQueryable<PurchaseOrder> query,
        HashSet<Guid>? accessibleOrderIds) =>
        accessibleOrderIds is null
            ? query
            : query.Where(order => accessibleOrderIds.Contains(order.Id));

    private static IQueryable<Invoice> ScopeInvoices(
        IQueryable<Invoice> query,
        HashSet<Guid>? accessibleOrderIds) =>
        accessibleOrderIds is null
            ? query
            : query.Where(invoice =>
                invoice.PurchaseOrderId != null
                && accessibleOrderIds.Contains(invoice.PurchaseOrderId.Value));

    private async Task<AssistantResponse> SpendingAsync(CancellationToken cancellationToken)
    {
        var scope = await AccessiblePurchaseOrderIdsAsync(cancellationToken);
        var since = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-12));

        var orders = await ScopeOrders(
                _dbContext.PurchaseOrders.AsNoTracking().Where(order => order.IssueDate >= since),
                scope)
            .ToListAsync(cancellationToken);

        // Only invoices for the purchase orders in the window count, so payments on older
        // orders can never make the outstanding amount negative.
        var orderIds = orders.Select(order => order.Id).ToHashSet();
        var invoices = await _dbContext.Invoices.AsNoTracking()
            .Include(invoice => invoice.Payments)
            .Where(invoice => invoice.PurchaseOrderId != null
                && orderIds.Contains(invoice.PurchaseOrderId.Value))
            .ToListAsync(cancellationToken);

        // Outstanding is what is owed on the invoices actually billed, not on the order
        // estimate, so extra invoices for the same order cannot read as an overpayment.
        var billedInvoices = invoices
            .Where(invoice => !invoice.IsDuplicate
                && invoice.Status is not InvoiceStatus.Rejected and not InvoiceStatus.Cancelled)
            .ToList();

        var ordered = orders.Sum(order => order.GrandTotal);
        var billed = billedInvoices.Sum(invoice => invoice.GrandTotal);
        var paid = billedInvoices.Sum(invoice => invoice.Payments.Sum(payment => payment.Amount));
        var outstanding = billed - paid;
        var position = outstanding < 0
            ? $"payments exceed the billed amount by {-outstanding:0.00}"
            : $"leaving {outstanding:0.00} outstanding";

        return new AssistantResponse(
            "spending_summary",
            $"Over the last 12 months there are {orders.Count} purchase orders ordered at {ordered:0.00}; "
            + $"{billedInvoices.Count} invoices billed {billed:0.00}, of which {paid:0.00} has been paid, {position}."
            + ScopeNote,
            new
            {
                purchaseOrderCount = orders.Count,
                invoiceCount = billedInvoices.Count,
                totalAmount = ordered,
                billedAmount = billed,
                paidAmount = paid,
                outstandingAmount = outstanding,
                scoped = !CanViewAll
            });
    }

    private async Task<AssistantResponse> VendorPerformanceAsync(CancellationToken cancellationToken)
    {
        var scope = await AccessiblePurchaseOrderIdsAsync(cancellationToken);

        var orders = await ScopeOrders(_dbContext.PurchaseOrders.AsNoTracking(), scope)
            .Select(order => new { order.VendorId, order.GrandTotal })
            .ToListAsync(cancellationToken);

        var byVendor = orders
            .GroupBy(order => order.VendorId)
            .Select(group => new
            {
                VendorId = group.Key,
                PurchaseOrders = group.Count(),
                Total = group.Sum(order => order.GrandTotal)
            })
            .OrderByDescending(group => group.Total)
            .ToList();

        var vendorIds = byVendor.Select(group => group.VendorId).ToList();
        var vendorNames = await _dbContext.Vendors.AsNoTracking()
            .Where(vendor => vendorIds.Contains(vendor.Id))
            .ToDictionaryAsync(vendor => vendor.Id, vendor => vendor.LegalName, cancellationToken);

        var invoices = await ScopeInvoices(_dbContext.Invoices.AsNoTracking(), scope)
            .CountAsync(cancellationToken);

        var top = byVendor.FirstOrDefault();
        var topName = top is null
            ? "none"
            : vendorNames.GetValueOrDefault(top.VendorId, "Unknown vendor");
        var topTotal = top?.Total ?? 0m;
        var total = orders.Sum(order => order.GrandTotal);

        return new AssistantResponse(
            "vendor_performance",
            $"There are {vendorIds.Count} vendors across {orders.Count} purchase orders worth {total:0.00}, "
            + $"with {invoices} linked invoices. The top vendor by spend is {topName} at {topTotal:0.00}."
            + ScopeNote,
            new
            {
                vendorCount = vendorIds.Count,
                purchaseOrderCount = orders.Count,
                totalAmount = total,
                invoiceCount = invoices,
                topVendor = topName,
                topVendorAmount = topTotal,
                scoped = !CanViewAll
            });
    }

    private async Task<AssistantResponse> DiscrepanciesAsync(CancellationToken cancellationToken)
    {
        var scope = await AccessiblePurchaseOrderIdsAsync(cancellationToken);

        var invoices = await ScopeInvoices(
                _dbContext.Invoices.AsNoTracking()
                    .Include(invoice => invoice.MatchingResults)
                    .ThenInclude(result => result.Discrepancies),
                scope)
            .ToListAsync(cancellationToken);

        var total = invoices.Sum(invoice =>
            invoice.MatchingResults.Sum(result => result.Discrepancies.Count));
        var resolved = invoices.Sum(invoice =>
            invoice.MatchingResults.Sum(result =>
                result.Discrepancies.Count(item => item.IsResolved)));
        var open = total - resolved;
        var affectedInvoices = invoices.Count(invoice =>
            invoice.MatchingResults.Any(result => result.Discrepancies.Count > 0));

        return new AssistantResponse(
            "discrepancy_summary",
            $"There are {total} invoice discrepancies across {affectedInvoices} invoices: "
            + $"{open} open and {resolved} resolved."
            + ScopeNote,
            new { total, open, resolved, affectedInvoices, scoped = !CanViewAll });
    }

    private async Task<AssistantResponse> PendingApprovalsAsync(CancellationToken cancellationToken)
    {
        var query = _dbContext.PurchaseRequests.AsNoTracking()
            .Where(request => request.Status == PurchaseRequestStatus.Submitted
                || request.Status == PurchaseRequestStatus.PendingApproval);

        if (!CanViewAll)
        {
            var userId = RequireUserId();

            if (_currentUser.IsInRole(RoleNames.DepartmentManager))
            {
                var departmentId = await _dbContext.Users.AsNoTracking()
                    .Where(user => user.Id == userId)
                    .Select(user => user.DepartmentId)
                    .SingleOrDefaultAsync(cancellationToken);

                query = query.Where(request => request.RequesterId == userId
                    || (departmentId != null && request.DepartmentId == departmentId));
            }
            else
            {
                query = query.Where(request => request.RequesterId == userId);
            }
        }

        var count = await query.CountAsync(cancellationToken);
        return new AssistantResponse(
            "pending_approvals",
            $"There are {count} purchase requests awaiting approval." + ScopeNote,
            new { pendingCount = count, scoped = !CanViewAll });
    }

    private async Task<AssistantResponse> InvoiceStatusAsync(CancellationToken cancellationToken)
    {
        var scope = await AccessiblePurchaseOrderIdsAsync(cancellationToken);

        var counts = await ScopeInvoices(_dbContext.Invoices.AsNoTracking(), scope)
            .GroupBy(invoice => invoice.Status)
            .Select(group => new { Status = group.Key.ToString(), Count = group.Count() })
            .ToListAsync(cancellationToken);

        if (counts.Count == 0)
        {
            return new AssistantResponse(
                "invoice_status",
                "There are no invoices in the records you can access.",
                Array.Empty<object>());
        }

        var summary = string.Join(", ", counts.Select(item => $"{item.Status}: {item.Count}"));
        return new AssistantResponse(
            "invoice_status",
            $"Invoice statuses: {summary}." + ScopeNote,
            counts);
    }

    private async Task<AssistantResponse> PurchaseOrderStatusAsync(CancellationToken cancellationToken)
    {
        var scope = await AccessiblePurchaseOrderIdsAsync(cancellationToken);

        var counts = await ScopeOrders(_dbContext.PurchaseOrders.AsNoTracking(), scope)
            .GroupBy(order => order.Status)
            .Select(group => new { Status = group.Key.ToString(), Count = group.Count() })
            .ToListAsync(cancellationToken);

        if (counts.Count == 0)
        {
            return new AssistantResponse(
                "purchase_order_status",
                "There are no purchase orders in the records you can access.",
                Array.Empty<object>());
        }

        var summary = string.Join(", ", counts.Select(item => $"{item.Status}: {item.Count}"));
        return new AssistantResponse(
            "purchase_order_status",
            $"Purchase order statuses: {summary}." + ScopeNote,
            counts);
    }
}
