using ProcureMind.Application.Common;

namespace ProcureMind.Application.Procurement;

public record DepartmentBudgetDto(
    Guid Id,
    Guid DepartmentId,
    string DepartmentName,
    int FiscalYear,
    string CurrencyCode,
    decimal Amount,
    string? Notes,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public record CreateDepartmentBudgetRequest(
    Guid DepartmentId,
    int FiscalYear,
    string CurrencyCode,
    decimal Amount,
    string? Notes);

public record UpdateDepartmentBudgetRequest(
    decimal Amount,
    string? Notes);

/// <summary>Budget, what is already committed or paid, and what is left.</summary>
public record BudgetPositionDto(
    Guid? BudgetId,
    Guid DepartmentId,
    string DepartmentName,
    int FiscalYear,
    string CurrencyCode,
    decimal BudgetAmount,
    decimal CommittedAmount,
    decimal PaidAmount,
    decimal PendingRequestAmount,
    decimal AvailableAmount,
    decimal UtilisationPercent);

public record BudgetCheckDto(
    bool WithinBudget,
    bool HasBudget,
    decimal AvailableAmount,
    decimal RequestedAmount,
    string Message);

public interface IDepartmentBudgetService
{
    Task<IReadOnlyList<DepartmentBudgetDto>> GetBudgetsAsync(
        int? fiscalYear,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BudgetPositionDto>> GetPositionsAsync(
        int fiscalYear,
        CancellationToken cancellationToken = default);

    Task<DepartmentBudgetDto> CreateAsync(
        CreateDepartmentBudgetRequest request,
        CancellationToken cancellationToken = default);

    Task<DepartmentBudgetDto> UpdateAsync(
        Guid id,
        UpdateDepartmentBudgetRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BudgetPositionDto> GetPositionAsync(
        Guid departmentId,
        int fiscalYear,
        string currencyCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Throws a 409 when the department has a budget for that year and currency and the
    /// amount would take committed + paid spending past it. Departments without a budget
    /// row are not blocked, so the check only binds where finance has set a limit.
    /// </summary>
    Task EnsureWithinBudgetAsync(
        Guid departmentId,
        decimal amount,
        string currencyCode,
        DateOnly onDate,
        string documentLabel,
        Guid? excludePurchaseOrderId = null,
        CancellationToken cancellationToken = default);
}
