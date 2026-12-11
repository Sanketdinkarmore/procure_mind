using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public class ApprovalRuleService : IApprovalRuleService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;

    public ApprovalRuleService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<IReadOnlyList<ApprovalRuleDto>> GetAllAsync(
        CancellationToken cancellationToken = default)
    {
        var rules = await _dbContext.ApprovalRules
            .AsNoTracking()
            .Include(rule => rule.Steps)
            .OrderBy(rule => rule.Priority)
            .ToListAsync(cancellationToken);

        return rules.Select(Map).ToList();
    }

    public async Task<ApprovalRuleDto> CreateAsync(
        CreateApprovalRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var entity = new ApprovalRule
        {
            Name = request.Name.Trim(),
            MinimumAmount = request.MinimumAmount,
            MaximumAmount = request.MaximumAmount,
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
            IsActive = request.IsActive,
            Priority = request.Priority,
            Steps = request.Steps
                .OrderBy(step => step.StepNumber)
                .Select(step => new ApprovalRuleStep
                {
                    StepNumber = step.StepNumber,
                    RequiredRole = step.RequiredRole,
                    MaximumApproverAmount = step.MaximumApproverAmount
                })
                .ToList()
        };

        _dbContext.ApprovalRules.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "ApprovalRule.Created",
            nameof(ApprovalRule),
            entity.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.Name,
                entity.MinimumAmount,
                entity.MaximumAmount,
                entity.CurrencyCode,
                entity.IsActive,
                entity.Priority,
                Steps = entity.Steps.Count
            })), cancellationToken);

        return Map(entity);
    }

    public async Task<ApprovalRuleDto> UpdateAsync(
        Guid id,
        UpdateApprovalRuleRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var entity = await _dbContext.ApprovalRules
            .Include(rule => rule.Steps)
            .SingleOrDefaultAsync(rule => rule.Id == id, cancellationToken)
            ?? throw new AppException("Approval rule not found.", 404);

        var before = JsonSerializer.Serialize(new
        {
            entity.Name,
            entity.MinimumAmount,
            entity.MaximumAmount,
            entity.CurrencyCode,
            entity.IsActive,
            entity.Priority,
            Steps = entity.Steps.Count
        });

        entity.Name = request.Name.Trim();
        entity.MinimumAmount = request.MinimumAmount;
        entity.MaximumAmount = request.MaximumAmount;
        entity.CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant();
        entity.IsActive = request.IsActive;
        entity.Priority = request.Priority;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        entity.Steps.Clear();
        foreach (var step in request.Steps.OrderBy(step => step.StepNumber))
        {
            var ruleStep = new ApprovalRuleStep
            {
                ApprovalRuleId = entity.Id,
                StepNumber = step.StepNumber,
                RequiredRole = step.RequiredRole,
                MaximumApproverAmount = step.MaximumApproverAmount
            };

            entity.Steps.Add(ruleStep);
            _dbContext.ApprovalRuleSteps.Add(ruleStep);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "ApprovalRule.Updated",
            nameof(ApprovalRule),
            entity.Id,
            BeforeJson: before,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.Name,
                entity.MinimumAmount,
                entity.MaximumAmount,
                entity.CurrencyCode,
                entity.IsActive,
                entity.Priority,
                Steps = entity.Steps.Count
            })), cancellationToken);

        return Map(entity);
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private static ApprovalRuleDto Map(ApprovalRule rule) =>
        new(
            rule.Id,
            rule.Name,
            rule.MinimumAmount,
            rule.MaximumAmount,
            rule.CurrencyCode,
            rule.IsActive,
            rule.Priority,
            rule.Steps
                .OrderBy(step => step.StepNumber)
                .Select(step => new ApprovalRuleStepDto(
                    step.Id,
                    step.StepNumber,
                    step.RequiredRole,
                    step.MaximumApproverAmount))
                .ToList());
}
