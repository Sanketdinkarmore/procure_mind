namespace ProcureMind.Application.Procurement;

public record ApprovalRuleStepInput(int StepNumber, string RequiredRole, decimal? MaximumApproverAmount);

public record ApprovalRuleStepDto(
    Guid Id,
    int StepNumber,
    string RequiredRole,
    decimal? MaximumApproverAmount);

public record CreateApprovalRuleRequest(
    string Name,
    decimal MinimumAmount,
    decimal? MaximumAmount,
    string CurrencyCode,
    bool IsActive,
    int Priority,
    IReadOnlyList<ApprovalRuleStepInput> Steps);

public record UpdateApprovalRuleRequest(
    string Name,
    decimal MinimumAmount,
    decimal? MaximumAmount,
    string CurrencyCode,
    bool IsActive,
    int Priority,
    IReadOnlyList<ApprovalRuleStepInput> Steps);

public record ApprovalRuleDto(
    Guid Id,
    string Name,
    decimal MinimumAmount,
    decimal? MaximumAmount,
    string CurrencyCode,
    bool IsActive,
    int Priority,
    IReadOnlyList<ApprovalRuleStepDto> Steps);

public interface IApprovalRuleService
{
    Task<IReadOnlyList<ApprovalRuleDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ApprovalRuleDto> CreateAsync(
        CreateApprovalRuleRequest request,
        CancellationToken cancellationToken = default);

    Task<ApprovalRuleDto> UpdateAsync(
        Guid id,
        UpdateApprovalRuleRequest request,
        CancellationToken cancellationToken = default);
}
