using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Common;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public class PurchaseRequestService : IPurchaseRequestService
{
    private static readonly string[] GlobalReadRoles =
    [
        RoleNames.Admin,
        RoleNames.ProcurementOfficer,
        RoleNames.FinanceOfficer
    ];

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly IDepartmentBudgetService _budgetService;
    private readonly IApprovalDelegationService _delegationService;
    private readonly ILogger<PurchaseRequestService> _logger;

    public PurchaseRequestService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        UserManager<ApplicationUser> userManager,
        IAuditService auditService,
        INotificationService notificationService,
        IDepartmentBudgetService budgetService,
        IApprovalDelegationService delegationService,
        ILogger<PurchaseRequestService> logger)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _userManager = userManager;
        _auditService = auditService;
        _notificationService = notificationService;
        _budgetService = budgetService;
        _delegationService = delegationService;
        _logger = logger;
    }

    public async Task<PagedResult<PurchaseRequestSummaryDto>> GetPagedAsync(
        PurchaseRequestListQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<PurchaseRequest> requests = _dbContext.PurchaseRequests.AsNoTracking();

        if (!CanViewAll)
        {
            if (_currentUser.IsInRole(RoleNames.DepartmentManager))
            {
                var departmentId = await GetMyDepartmentIdAsync(userId, cancellationToken);
                requests = requests.Where(request => request.RequesterId == userId
                    || (departmentId != null && request.DepartmentId == departmentId));
            }
            else
            {
                requests = requests.Where(request => request.RequesterId == userId);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ParseStatus(query.Status);
            requests = requests.Where(request => request.Status == status);
        }

        if (query.DepartmentId is not null)
        {
            requests = requests.Where(request => request.DepartmentId == query.DepartmentId);
        }

        if (query.RequesterId is not null)
        {
            requests = requests.Where(request => request.RequesterId == query.RequesterId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            requests = requests.Where(request =>
                request.RequestNumber.Contains(search) || request.Title.Contains(search));
        }

        if (query.AwaitingMyAction)
        {
            var roles = _currentUser.Roles.ToList();
            requests = requests
                .Where(request => request.RequesterId != userId
                    && request.Approvals.Any(instance => instance.Status == ApprovalInstanceStatus.Pending
                        && instance.Steps.Any(step => step.StepNumber == instance.CurrentStep
                            && roles.Contains(step.RequiredRole))));
        }

        var joined = from request in requests
                     join department in _dbContext.Departments on request.DepartmentId equals department.Id
                     join requester in _dbContext.Users on request.RequesterId equals requester.Id
                     select new
                     {
                         Request = request,
                         DepartmentName = department.Name,
                         RequesterName = requester.FirstName + " " + requester.LastName
                     };

        joined = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            "requestnumber" => query.SortDescending
                ? joined.OrderByDescending(x => x.Request.RequestNumber)
                : joined.OrderBy(x => x.Request.RequestNumber),
            "title" => query.SortDescending
                ? joined.OrderByDescending(x => x.Request.Title)
                : joined.OrderBy(x => x.Request.Title),
            "estimatedtotal" => query.SortDescending
                ? joined.OrderByDescending(x => x.Request.EstimatedTotal)
                : joined.OrderBy(x => x.Request.EstimatedTotal),
            "status" => query.SortDescending
                ? joined.OrderByDescending(x => x.Request.Status)
                : joined.OrderBy(x => x.Request.Status),
            _ => query.SortDescending
                ? joined.OrderByDescending(x => x.Request.CreatedAtUtc)
                : joined.OrderBy(x => x.Request.CreatedAtUtc)
        };

        var totalCount = await joined.CountAsync(cancellationToken);
        var items = await joined
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new PurchaseRequestSummaryDto(
                x.Request.Id,
                x.Request.RequestNumber,
                x.Request.Title,
                x.Request.RequesterId,
                x.RequesterName,
                x.Request.DepartmentId,
                x.DepartmentName,
                x.Request.CurrencyCode,
                x.Request.EstimatedTotal,
                x.Request.Priority,
                x.Request.Status,
                x.Request.RequestedDeliveryDate,
                x.Request.CreatedAtUtc,
                x.Request.SubmittedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<PurchaseRequestSummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task<PurchaseRequestDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var request = await QueryWithDetails()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        await EnsureCanViewAsync(request, cancellationToken);
        return await MapDetailAsync(request, cancellationToken);
    }

    public async Task<PurchaseRequestDto> CreateAsync(
        CreatePurchaseRequestRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var departmentId = await ResolveDepartmentAsync(
            request.DepartmentId,
            existingDepartmentId: null,
            userId,
            cancellationToken);

        await EnsureDepartmentExistsAsync(departmentId, cancellationToken);

        var entity = new PurchaseRequest
        {
            RequestNumber = await NextRequestNumberAsync(cancellationToken),
            RequesterId = userId,
            DepartmentId = departmentId,
            Title = request.Title.Trim(),
            Description = TrimToNull(request.Description),
            BusinessJustification = request.BusinessJustification.Trim(),
            Priority = request.Priority,
            CurrencyCode = NormalizeCurrency(request.CurrencyCode),
            RequestedDeliveryDate = request.RequestedDeliveryDate,
            Status = PurchaseRequestStatus.Draft
        };

        ReplaceItems(entity, request.Items);
        entity.StatusHistory.Add(new PurchaseRequestStatusHistory
        {
            PurchaseRequestId = entity.Id,
            FromStatus = null,
            ToStatus = PurchaseRequestStatus.Draft,
            ChangedByUserId = userId,
            Comment = "Created"
        });

        _dbContext.PurchaseRequests.Add(entity);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "PurchaseRequest.Created",
            nameof(PurchaseRequest),
            entity.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.RequestNumber,
                entity.Title,
                entity.DepartmentId,
                entity.CurrencyCode,
                entity.EstimatedTotal
            })), cancellationToken);

        return await MapDetailAsync(entity, cancellationToken);
    }

    public async Task<PurchaseRequestDto> UpdateAsync(
        Guid id,
        UpdatePurchaseRequestRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        EnsureOwnerOrAdmin(entity, userId);

        if (entity.Status is not (PurchaseRequestStatus.Draft or PurchaseRequestStatus.ChangesRequested))
        {
            throw new AppException("Only draft or changes-requested purchase requests can be edited.", 409);
        }

        var departmentId = await ResolveDepartmentAsync(
            request.DepartmentId,
            entity.DepartmentId,
            userId,
            cancellationToken);

        await EnsureDepartmentExistsAsync(departmentId, cancellationToken);

        var before = JsonSerializer.Serialize(new
        {
            entity.Title,
            entity.DepartmentId,
            entity.CurrencyCode,
            entity.EstimatedTotal,
            entity.Priority,
            entity.RequestedDeliveryDate
        });

        entity.Title = request.Title.Trim();
        entity.Description = TrimToNull(request.Description);
        entity.BusinessJustification = request.BusinessJustification.Trim();
        entity.DepartmentId = departmentId;
        entity.Priority = request.Priority;
        entity.CurrencyCode = NormalizeCurrency(request.CurrencyCode);
        entity.RequestedDeliveryDate = request.RequestedDeliveryDate;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        ReplaceItems(entity, request.Items);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "PurchaseRequest.Updated",
            nameof(PurchaseRequest),
            entity.Id,
            BeforeJson: before,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.Title,
                entity.DepartmentId,
                entity.CurrencyCode,
                entity.EstimatedTotal,
                entity.Priority,
                entity.RequestedDeliveryDate
            })), cancellationToken);

        return await MapDetailAsync(entity, cancellationToken);
    }

    public async Task<PurchaseRequestDto> SubmitAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        EnsureOwnerOrAdmin(entity, userId);

        if (entity.Status is not (PurchaseRequestStatus.Draft or PurchaseRequestStatus.ChangesRequested))
        {
            throw new AppException("Only draft or changes-requested purchase requests can be submitted.", 409);
        }

        if (entity.Items.Count == 0)
        {
            throw new AppException("Add at least one line item before submitting.");
        }

        if (entity.EstimatedTotal <= 0)
        {
            throw new AppException("Estimated total must be greater than zero before submitting.");
        }

        await _budgetService.EnsureWithinBudgetAsync(
            entity.DepartmentId,
            entity.EstimatedTotal,
            entity.CurrencyCode,
            DateOnly.FromDateTime(DateTime.UtcNow),
            $"Purchase request {entity.RequestNumber}",
            cancellationToken: cancellationToken);

        var rules = await _dbContext.ApprovalRules
            .Include(rule => rule.Steps)
            .Where(rule => rule.IsActive)
            .ToListAsync(cancellationToken);

        var rule = ApprovalRuleResolver.Resolve(rules, entity.EstimatedTotal, entity.CurrencyCode)
            ?? throw new AppException(
                $"No active approval rule covers {entity.CurrencyCode} {entity.EstimatedTotal:N2}. Configure an approval rule first.");

        if (rule.Steps.Count == 0)
        {
            throw new AppException("The matched approval rule has no approval steps configured.");
        }

        var now = DateTime.UtcNow;

        foreach (var pending in entity.Approvals.Where(instance => instance.Status == ApprovalInstanceStatus.Pending))
        {
            pending.Status = ApprovalInstanceStatus.Cancelled;
            pending.CompletedAtUtc = now;
        }

        var instance = new ApprovalInstance
        {
            PurchaseRequestId = entity.Id,
            ApprovalRuleId = rule.Id,
            CurrentStep = 1,
            Status = ApprovalInstanceStatus.Pending,
            CreatedAtUtc = now,
            Steps = rule.Steps
                .OrderBy(step => step.StepNumber)
                .Select(step => new ApprovalInstanceStep
                {
                    StepNumber = step.StepNumber,
                    RequiredRole = step.RequiredRole,
                    MaximumApproverAmount = step.MaximumApproverAmount
                })
                .ToList()
        };

        // New dependents of an already-tracked aggregate must be added explicitly;
        // otherwise EF tracks them as existing rows because their GUID keys are set.
        entity.Approvals.Add(instance);
        _dbContext.ApprovalInstances.Add(instance);

        entity.SubmittedAtUtc = now;
        ChangeStatus(entity, PurchaseRequestStatus.Submitted, userId, "Submitted for approval");
        ChangeStatus(entity, PurchaseRequestStatus.PendingApproval, userId, $"Approval rule: {rule.Name}");

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "PurchaseRequest.Submitted",
            nameof(PurchaseRequest),
            entity.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.RequestNumber,
                entity.EstimatedTotal,
                ApprovalRuleId = rule.Id,
                Steps = rule.Steps.Count
            })), cancellationToken);

        await TryNotifyAsync(
            () => _notificationService.NotifyApprovalRequiredAsync(
                entity, instance, instance.CurrentStep, cancellationToken),
            entity.Id);

        return await MapDetailAsync(entity, cancellationToken);
    }

    public async Task<PurchaseRequestDto> CancelAsync(
        Guid id,
        CancelPurchaseRequestRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        EnsureOwnerOrAdmin(entity, userId);

        if (entity.Status is not (PurchaseRequestStatus.Draft
            or PurchaseRequestStatus.PendingApproval
            or PurchaseRequestStatus.ChangesRequested))
        {
            throw new AppException("This purchase request can no longer be cancelled.", 409);
        }

        var now = DateTime.UtcNow;
        foreach (var pending in entity.Approvals.Where(instance => instance.Status == ApprovalInstanceStatus.Pending))
        {
            pending.Status = ApprovalInstanceStatus.Cancelled;
            pending.CompletedAtUtc = now;
        }

        ChangeStatus(entity, PurchaseRequestStatus.Cancelled, userId, TrimToNull(request.Reason) ?? "Cancelled");
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "PurchaseRequest.Cancelled",
            nameof(PurchaseRequest),
            entity.Id,
            Reason: TrimToNull(request.Reason)), cancellationToken);

        return await MapDetailAsync(entity, cancellationToken);
    }

    public async Task<ApprovalTimelineDto> GetApprovalsAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var entity = await QueryWithDetails()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        await EnsureCanViewAsync(entity, cancellationToken);

        var instance = entity.Approvals
            .OrderByDescending(approval => approval.CreatedAtUtc)
            .FirstOrDefault()
            ?? throw new AppException("This purchase request has no approval workflow yet.", 404);

        var approverNames = await GetUserNamesAsync(
            instance.Decisions.Select(decision => decision.ApproverUserId),
            cancellationToken);

        var steps = instance.Steps
            .OrderBy(step => step.StepNumber)
            .Select(step =>
            {
                var decision = instance.Decisions
                    .Where(d => d.StepNumber == step.StepNumber)
                    .OrderByDescending(d => d.DecidedAtUtc)
                    .FirstOrDefault();

                var state = decision is not null
                    ? decision.Decision.ToString()
                    : step.StepNumber == instance.CurrentStep && instance.Status == ApprovalInstanceStatus.Pending
                        ? "AwaitingDecision"
                        : step.StepNumber < instance.CurrentStep
                            ? "Completed"
                            : "Pending";

                return new ApprovalStepDto(
                    step.StepNumber,
                    step.RequiredRole,
                    step.MaximumApproverAmount,
                    state,
                    decision is null ? null : approverNames.GetValueOrDefault(decision.ApproverUserId),
                    decision?.Comments,
                    decision?.DecidedAtUtc);
            })
            .ToList();

        return new ApprovalTimelineDto(
            instance.Id,
            instance.Status,
            instance.CurrentStep,
            instance.CreatedAtUtc,
            instance.CompletedAtUtc,
            steps);
    }

    public async Task<PurchaseRequestDto> DecideAsync(
        Guid id,
        ApprovalDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var entity = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        var instance = entity.Approvals
            .OrderByDescending(approval => approval.CreatedAtUtc)
            .FirstOrDefault()
            ?? throw new AppException("This purchase request has no approval workflow.", 409);

        var step = instance.Steps
            .SingleOrDefault(s => s.StepNumber == instance.CurrentStep)
            ?? throw new AppException("The current approval step could not be resolved.", 409);

        var approver = await _dbContext.Users
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken)
            ?? throw new AppException("Authenticated user was not found.", 401);

        if (!approver.IsActive)
        {
            throw new AppException("This account is deactivated.", 403);
        }

        // An active delegation lets the delegate act with the delegator's authority for
        // this step. The delegate must already hold the step's role, so no access is widened.
        var onBehalfOfUserId = await _delegationService.ResolveDelegatorAsync(
            userId,
            step.RequiredRole,
            DateOnly.FromDateTime(DateTime.UtcNow),
            cancellationToken);

        var authority = onBehalfOfUserId is { } delegatorId
            ? await _dbContext.Users.SingleOrDefaultAsync(user => user.Id == delegatorId, cancellationToken)
            : approver;

        if (authority is null || !authority.IsActive)
        {
            throw new AppException("The delegating approver's account is not active.", 403);
        }

        var roles = await _userManager.GetRolesAsync(authority);

        ApprovalPolicy.EnsureCanDecide(new ApprovalDecisionContext(
            userId,
            roles.ToList(),
            authority.DepartmentId,
            entity.RequesterId,
            entity.DepartmentId,
            entity.EstimatedTotal,
            step.RequiredRole,
            instance.CurrentStep,
            instance.Steps.Count,
            step.MaximumApproverAmount,
            entity.Status,
            instance.Status));

        var now = DateTime.UtcNow;
        var comments = TrimToNull(request.Comments);

        var decision = new ApprovalDecision
        {
            ApprovalInstanceId = instance.Id,
            ApproverUserId = userId,
            OnBehalfOfUserId = onBehalfOfUserId,
            StepNumber = instance.CurrentStep,
            Decision = request.Decision,
            Comments = comments,
            DecidedAtUtc = now
        };

        instance.Decisions.Add(decision);
        _dbContext.ApprovalDecisions.Add(decision);

        switch (request.Decision)
        {
            case ApprovalDecisionType.Approved
                when ApprovalPolicy.IsFinalStep(instance.CurrentStep, instance.Steps.Count):
                instance.Status = ApprovalInstanceStatus.Approved;
                instance.CompletedAtUtc = now;
                ChangeStatus(entity, PurchaseRequestStatus.Approved, userId, comments ?? "Final approval granted");
                break;

            case ApprovalDecisionType.Approved:
                instance.CurrentStep += 1;
                entity.UpdatedAtUtc = now;
                break;

            case ApprovalDecisionType.Rejected:
                instance.Status = ApprovalInstanceStatus.Rejected;
                instance.CompletedAtUtc = now;
                ChangeStatus(entity, PurchaseRequestStatus.Rejected, userId, comments);
                break;

            case ApprovalDecisionType.ChangesRequested:
                instance.Status = ApprovalInstanceStatus.ChangesRequested;
                instance.CompletedAtUtc = now;
                ChangeStatus(entity, PurchaseRequestStatus.ChangesRequested, userId, comments);
                break;
        }

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            $"PurchaseRequest.Approval.{request.Decision}",
            nameof(PurchaseRequest),
            entity.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                instance.Id,
                instance.CurrentStep,
                instance.Status,
                Decision = request.Decision,
                OnBehalfOfUserId = onBehalfOfUserId
            }),
            Reason: comments), cancellationToken);

        await TryNotifyAsync(
            () => _notificationService.NotifyApprovalDecidedAsync(
                entity, instance, decision, cancellationToken),
            entity.Id);

        return await MapDetailAsync(entity, cancellationToken);
    }

    /// <summary>
    /// Notification delivery must never fail the approval action itself; the failure is
    /// logged and the action stays committed.
    /// </summary>
    private async Task TryNotifyAsync(Func<Task> notify, Guid purchaseRequestId)
    {
        try
        {
            await notify();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(
                exception,
                "Could not record notifications for purchase request {PurchaseRequestId}",
                purchaseRequestId);
        }
    }

    private IQueryable<PurchaseRequest> QueryWithDetails() =>
        _dbContext.PurchaseRequests
            .Include(request => request.Items)
            .Include(request => request.StatusHistory)
            .Include(request => request.Approvals).ThenInclude(approval => approval.Steps)
            .Include(request => request.Approvals).ThenInclude(approval => approval.Decisions);

    private bool CanViewAll => GlobalReadRoles.Any(_currentUser.IsInRole);

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private async Task<Guid?> GetMyDepartmentIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await _dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task EnsureCanViewAsync(PurchaseRequest request, CancellationToken cancellationToken)
    {
        if (CanViewAll || request.RequesterId == RequireUserId())
        {
            return;
        }

        if (_currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            var departmentId = await GetMyDepartmentIdAsync(RequireUserId(), cancellationToken);
            if (departmentId is not null && departmentId == request.DepartmentId)
            {
                return;
            }
        }

        throw new AppException("You do not have access to this purchase request.", 403);
    }

    private void EnsureOwnerOrAdmin(PurchaseRequest request, Guid userId)
    {
        if (request.RequesterId != userId && !_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("You can only modify your own purchase requests.", 403);
        }
    }

    private async Task<Guid> ResolveDepartmentAsync(
        Guid? requestedDepartmentId,
        Guid? existingDepartmentId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var myDepartmentId = await GetMyDepartmentIdAsync(userId, cancellationToken);

        if (!_currentUser.IsInRole(RoleNames.Admin))
        {
            if (myDepartmentId is null)
            {
                throw new AppException("Your account is not assigned to a department.");
            }

            if (requestedDepartmentId is not null && requestedDepartmentId != myDepartmentId)
            {
                throw new AppException("You can only raise purchase requests for your own department.", 403);
            }

            if (existingDepartmentId is not null && existingDepartmentId != myDepartmentId)
            {
                throw new AppException("You can only modify purchase requests from your own department.", 403);
            }

            return myDepartmentId.Value;
        }

        return requestedDepartmentId
            ?? existingDepartmentId
            ?? myDepartmentId
            ?? throw new AppException("A department is required to create a purchase request.");
    }

    private async Task EnsureDepartmentExistsAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Departments
            .AnyAsync(department => department.Id == departmentId && department.IsActive, cancellationToken);

        if (!exists)
        {
            throw new AppException("Department not found or inactive.");
        }
    }

    private async Task<string> NextRequestNumberAsync(CancellationToken cancellationToken)
    {
        var prefix = $"PR-{DateTime.UtcNow.Year}-";
        var lastNumber = await _dbContext.PurchaseRequests
            .Where(request => request.RequestNumber.StartsWith(prefix))
            .OrderByDescending(request => request.RequestNumber)
            .Select(request => request.RequestNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var next = 1;
        if (lastNumber is not null
            && int.TryParse(lastNumber[prefix.Length..], out var parsed))
        {
            next = parsed + 1;
        }

        return $"{prefix}{next:D6}";
    }

    private void ReplaceItems(PurchaseRequest request, IReadOnlyList<PurchaseRequestItemInput> items)
    {
        request.Items.Clear();

        foreach (var item in items)
        {
            var lineItem = new PurchaseRequestItem
            {
                PurchaseRequestId = request.Id,
                ItemName = item.ItemName.Trim(),
                Description = TrimToNull(item.Description),
                Quantity = item.Quantity,
                UnitOfMeasure = item.UnitOfMeasure.Trim(),
                EstimatedUnitPrice = item.EstimatedUnitPrice,
                EstimatedLineTotal = PurchaseRequestCalculator.CalculateLineTotal(
                    item.Quantity,
                    item.EstimatedUnitPrice),
                SpecificationsJson = TrimToNull(item.SpecificationsJson)
            };

            request.Items.Add(lineItem);
            _dbContext.PurchaseRequestItems.Add(lineItem);
        }

        request.EstimatedTotal = PurchaseRequestCalculator.CalculateTotal(items);
    }

    private void ChangeStatus(
        PurchaseRequest request,
        PurchaseRequestStatus toStatus,
        Guid actorUserId,
        string? comment)
    {
        if (request.Status == toStatus)
        {
            return;
        }

        var history = new PurchaseRequestStatusHistory
        {
            PurchaseRequestId = request.Id,
            FromStatus = request.Status,
            ToStatus = toStatus,
            ChangedByUserId = actorUserId,
            Comment = comment
        };

        request.StatusHistory.Add(history);
        _dbContext.PurchaseRequestStatusHistory.Add(history);

        request.Status = toStatus;
        request.UpdatedAtUtc = DateTime.UtcNow;
    }

    private async Task<PurchaseRequestDto> MapDetailAsync(
        PurchaseRequest request,
        CancellationToken cancellationToken)
    {
        var requesterName = await GetUserNameAsync(request.RequesterId, cancellationToken);
        var departmentName = await _dbContext.Departments
            .Where(department => department.Id == request.DepartmentId)
            .Select(department => department.Name)
            .SingleOrDefaultAsync(cancellationToken)
            ?? string.Empty;

        var historyNames = await GetUserNamesAsync(
            request.StatusHistory.Select(history => history.ChangedByUserId),
            cancellationToken);

        var items = request.Items
            .OrderBy(item => item.CreatedAtUtc)
            .Select(item => new PurchaseRequestItemDto(
                item.Id,
                item.ItemName,
                item.Description,
                item.Quantity,
                item.UnitOfMeasure,
                item.EstimatedUnitPrice,
                item.EstimatedLineTotal,
                item.SpecificationsJson))
            .ToList();

        var history = request.StatusHistory
            .OrderBy(entry => entry.CreatedAtUtc)
            .Select(entry => new StatusHistoryDto(
                entry.FromStatus,
                entry.ToStatus,
                historyNames.GetValueOrDefault(entry.ChangedByUserId) ?? "Unknown",
                entry.Comment,
                entry.CreatedAtUtc))
            .ToList();

        return new PurchaseRequestDto(
            request.Id,
            request.RequestNumber,
            request.Title,
            request.Description,
            request.BusinessJustification,
            request.RequesterId,
            requesterName,
            request.DepartmentId,
            departmentName,
            request.CurrencyCode,
            request.EstimatedTotal,
            request.Priority,
            request.Status,
            request.RequestedDeliveryDate,
            request.CreatedAtUtc,
            request.SubmittedAtUtc,
            items,
            history);
    }

    private async Task<string> GetUserNameAsync(Guid userId, CancellationToken cancellationToken) =>
        await _dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.FirstName + " " + user.LastName)
            .SingleOrDefaultAsync(cancellationToken)
        ?? string.Empty;

    private async Task<Dictionary<Guid, string>> GetUserNamesAsync(
        IEnumerable<Guid> userIds,
        CancellationToken cancellationToken)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await _dbContext.Users
            .Where(user => ids.Contains(user.Id))
            .Select(user => new
            {
                user.Id,
                Name = user.FirstName + " " + user.LastName
            })
            .ToDictionaryAsync(entry => entry.Id, entry => entry.Name, cancellationToken);
    }

    private static PurchaseRequestStatus ParseStatus(string status)
    {
        try
        {
            return EnumWire.FromWire<PurchaseRequestStatus>(status);
        }
        catch (ArgumentException)
        {
            throw new AppException($"Unknown purchase request status '{status}'.");
        }
    }

    private static string NormalizeCurrency(string currencyCode) => currencyCode.Trim().ToUpperInvariant();

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException(
                "The purchase request was modified by another user. Reload it and try again.", 409);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new AppException(
                "A uniqueness constraint was violated. Reload the record and try again.", 409);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is Microsoft.Data.SqlClient.SqlException sql
        && sql.Number is 2601 or 2627;
}
