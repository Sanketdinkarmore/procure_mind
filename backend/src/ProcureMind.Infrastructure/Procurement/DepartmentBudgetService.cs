using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Department budgets. Encumbrance is always derived from live purchase orders and
/// recorded payments, so the position can be recomputed at any time and never disagrees
/// with the documents that created it.
/// </summary>
public sealed class DepartmentBudgetService : IDepartmentBudgetService
{
    private static readonly PurchaseOrderStatus[] CommittedStatuses =
    [
        PurchaseOrderStatus.Approved,
        PurchaseOrderStatus.Issued,
        PurchaseOrderStatus.PartiallyReceived
    ];

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;

    public DepartmentBudgetService(ProcureMindDbContext dbContext, ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
    }

    public async Task<IReadOnlyList<DepartmentBudgetDto>> GetBudgetsAsync(
        int? fiscalYear,
        CancellationToken cancellationToken = default)
    {
        EnsureCanRead();

        var query = _dbContext.DepartmentBudgets.AsNoTracking();

        if (fiscalYear is { } year)
        {
            query = query.Where(budget => budget.FiscalYear == year);
        }

        var budgets = await query
            .OrderByDescending(budget => budget.FiscalYear)
            .ThenBy(budget => budget.DepartmentId)
            .ToListAsync(cancellationToken);

        var departments = await DepartmentNamesAsync(cancellationToken);

        return budgets
            .Select(budget => new DepartmentBudgetDto(
                budget.Id,
                budget.DepartmentId,
                departments.GetValueOrDefault(budget.DepartmentId, "Unknown department"),
                budget.FiscalYear,
                budget.CurrencyCode,
                budget.Amount,
                budget.Notes,
                budget.CreatedAtUtc,
                budget.UpdatedAtUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<BudgetPositionDto>> GetPositionsAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default)
    {
        EnsureCanRead();

        var departments = await _dbContext.Departments
            .AsNoTracking()
            .Where(department => department.IsActive)
            .OrderBy(department => department.Name)
            .ToListAsync(cancellationToken);

        var budgets = await _dbContext.DepartmentBudgets
            .AsNoTracking()
            .Where(budget => budget.FiscalYear == fiscalYear)
            .ToListAsync(cancellationToken);

        var positions = new List<BudgetPositionDto>();

        foreach (var department in departments)
        {
            var budgetsForDepartment = budgets
                .Where(budget => budget.DepartmentId == department.Id)
                .ToList();

            if (budgetsForDepartment.Count == 0)
            {
                var position = await ComputePositionAsync(
                    department.Id, department.Name, fiscalYear, "INR", null, cancellationToken);
                positions.Add(position);
                continue;
            }

            foreach (var budget in budgetsForDepartment.OrderBy(budget => budget.CurrencyCode))
            {
                positions.Add(await ComputePositionAsync(
                    department.Id,
                    department.Name,
                    fiscalYear,
                    budget.CurrencyCode,
                    budget,
                    cancellationToken));
            }
        }

        return positions;
    }

    public async Task<DepartmentBudgetDto> CreateAsync(
        CreateDepartmentBudgetRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        if (request.Amount < 0)
        {
            throw new AppException("A budget amount cannot be negative.", 400);
        }

        var currency = NormaliseCurrency(request.CurrencyCode);
        var departmentExists = await _dbContext.Departments
            .AnyAsync(department => department.Id == request.DepartmentId, cancellationToken);

        if (!departmentExists)
        {
            throw new AppException("Department not found.", 404);
        }

        var duplicate = await _dbContext.DepartmentBudgets.AnyAsync(
            budget => budget.DepartmentId == request.DepartmentId
                && budget.FiscalYear == request.FiscalYear
                && budget.CurrencyCode == currency,
            cancellationToken);

        if (duplicate)
        {
            throw new AppException(
                "That department already has a budget for this year and currency. Edit the existing budget instead.",
                409);
        }

        var entity = new DepartmentBudget
        {
            DepartmentId = request.DepartmentId,
            FiscalYear = request.FiscalYear,
            CurrencyCode = currency,
            Amount = decimal.Round(request.Amount, 2),
            Notes = TrimToNull(request.Notes),
            CreatedByUserId = _currentUser.UserId
        };

        _dbContext.DepartmentBudgets.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var departments = await DepartmentNamesAsync(cancellationToken);

        return new DepartmentBudgetDto(
            entity.Id,
            entity.DepartmentId,
            departments.GetValueOrDefault(entity.DepartmentId, "Unknown department"),
            entity.FiscalYear,
            entity.CurrencyCode,
            entity.Amount,
            entity.Notes,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }

    public async Task<DepartmentBudgetDto> UpdateAsync(
        Guid id,
        UpdateDepartmentBudgetRequest request,
        CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        if (request.Amount < 0)
        {
            throw new AppException("A budget amount cannot be negative.", 400);
        }

        var entity = await _dbContext.DepartmentBudgets
            .SingleOrDefaultAsync(budget => budget.Id == id, cancellationToken)
            ?? throw new AppException("Budget not found.", 404);

        entity.Amount = decimal.Round(request.Amount, 2);
        entity.Notes = TrimToNull(request.Notes);
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var departments = await DepartmentNamesAsync(cancellationToken);

        return new DepartmentBudgetDto(
            entity.Id,
            entity.DepartmentId,
            departments.GetValueOrDefault(entity.DepartmentId, "Unknown department"),
            entity.FiscalYear,
            entity.CurrencyCode,
            entity.Amount,
            entity.Notes,
            entity.CreatedAtUtc,
            entity.UpdatedAtUtc);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        EnsureAdmin();

        var entity = await _dbContext.DepartmentBudgets
            .SingleOrDefaultAsync(budget => budget.Id == id, cancellationToken)
            ?? throw new AppException("Budget not found.", 404);

        _dbContext.DepartmentBudgets.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<BudgetPositionDto> GetPositionAsync(
        Guid departmentId,
        int fiscalYear,
        string currencyCode,
        CancellationToken cancellationToken = default)
    {
        var currency = NormaliseCurrency(currencyCode);
        var departmentName = await _dbContext.Departments
            .AsNoTracking()
            .Where(department => department.Id == departmentId)
            .Select(department => department.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "Unknown department";

        var budget = await _dbContext.DepartmentBudgets
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.DepartmentId == departmentId
                && row.FiscalYear == fiscalYear
                && row.CurrencyCode == currency, cancellationToken);

        return await ComputePositionAsync(
            departmentId, departmentName, fiscalYear, currency, budget, cancellationToken);
    }

    public async Task EnsureWithinBudgetAsync(
        Guid departmentId,
        decimal amount,
        string currencyCode,
        DateOnly onDate,
        string documentLabel,
        Guid? excludePurchaseOrderId = null,
        CancellationToken cancellationToken = default)
    {
        var currency = NormaliseCurrency(currencyCode);
        var position = await GetPositionAsync(departmentId, onDate.Year, currency, cancellationToken);

        // No budget row means finance has not set a limit for this department/year/currency.
        if (position.BudgetId is null || position.BudgetAmount <= 0)
        {
            return;
        }

        var available = position.AvailableAmount;

        // This order is already counted as committed, so add its own value back while checking it.
        if (excludePurchaseOrderId is { } excludedId)
        {
            available += await _dbContext.PurchaseOrders
                .AsNoTracking()
                .Where(order => order.Id == excludedId)
                .Select(order => order.GrandTotal)
                .SingleOrDefaultAsync(cancellationToken);
        }

        if (amount <= available)
        {
            return;
        }

        throw new AppException(
            $"{documentLabel} of {currency} {amount:N2} exceeds the remaining {position.FiscalYear} "
            + $"budget for {position.DepartmentName}. Available: {currency} {available:N2} "
            + $"(budget {currency} {position.BudgetAmount:N2}, committed {currency} {position.CommittedAmount:N2}, "
            + $"paid {currency} {position.PaidAmount:N2}). Raise the budget or reduce the spend.",
            409);
    }

    private async Task<BudgetPositionDto> ComputePositionAsync(
        Guid departmentId,
        string departmentName,
        int fiscalYear,
        string currencyCode,
        DepartmentBudget? budget,
        CancellationToken cancellationToken)
    {
        var orders = await _dbContext.PurchaseOrders
            .AsNoTracking()
            .Where(order => order.CurrencyCode == currencyCode
                && order.IssueDate.Year == fiscalYear
                && (order.Status == PurchaseOrderStatus.Approved
                    || order.Status == PurchaseOrderStatus.Issued
                    || order.Status == PurchaseOrderStatus.PartiallyReceived))
            .Join(
                _dbContext.PurchaseRequests.AsNoTracking(),
                order => order.PurchaseRequestId,
                request => request.Id,
                (order, request) => new { order.GrandTotal, request.DepartmentId })
            .Where(row => row.DepartmentId == departmentId)
            .ToListAsync(cancellationToken);

        var committed = orders.Sum(row => row.GrandTotal);

        var payments = await _dbContext.InvoicePayments
            .AsNoTracking()
            .Join(
                _dbContext.Invoices.AsNoTracking(),
                payment => payment.InvoiceId,
                invoice => invoice.Id,
                (payment, invoice) => new
                {
                    payment.Amount,
                    invoice.CurrencyCode,
                    invoice.PurchaseOrderId
                })
            .Where(row => row.CurrencyCode == currencyCode && row.PurchaseOrderId != null)
            .Join(
                _dbContext.PurchaseOrders.AsNoTracking(),
                row => row.PurchaseOrderId,
                order => order.Id,
                (row, order) => new { row.Amount, order.IssueDate, order.PurchaseRequestId })
            .Where(row => row.IssueDate.Year == fiscalYear)
            .Join(
                _dbContext.PurchaseRequests.AsNoTracking(),
                row => row.PurchaseRequestId,
                request => request.Id,
                (row, request) => new { row.Amount, request.DepartmentId })
            .Where(row => row.DepartmentId == departmentId)
            .ToListAsync(cancellationToken);

        var paid = payments.Sum(row => row.Amount);

        var pending = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(request => request.DepartmentId == departmentId
                && request.CurrencyCode == currencyCode
                && request.CreatedAtUtc.Year == fiscalYear
                && (request.Status == PurchaseRequestStatus.PendingApproval
                    || request.Status == PurchaseRequestStatus.Submitted))
            .SumAsync(request => (decimal?)request.EstimatedTotal, cancellationToken) ?? 0m;

        var budgetAmount = budget?.Amount ?? 0m;
        var available = budgetAmount - committed - paid;
        var utilisation = budgetAmount <= 0
            ? 0m
            : Math.Round((committed + paid) / budgetAmount * 100m, 2);

        return new BudgetPositionDto(
            budget?.Id,
            departmentId,
            departmentName,
            fiscalYear,
            currencyCode,
            budgetAmount,
            committed,
            paid,
            pending,
            available,
            utilisation);
    }

    private async Task<Dictionary<Guid, string>> DepartmentNamesAsync(CancellationToken cancellationToken) =>
        await _dbContext.Departments
            .AsNoTracking()
            .ToDictionaryAsync(department => department.Id, department => department.Name, cancellationToken);

    private void EnsureAdmin()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("Only administrators can manage department budgets.", 403);
        }
    }

    private void EnsureCanRead()
    {
        if (!(_currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.FinanceOfficer)
            || _currentUser.IsInRole(RoleNames.ProcurementOfficer)
            || _currentUser.IsInRole(RoleNames.DepartmentManager)))
        {
            throw new AppException("You are not allowed to view department budgets.", 403);
        }
    }

    private static string NormaliseCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "INR" : value.Trim().ToUpperInvariant();

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
