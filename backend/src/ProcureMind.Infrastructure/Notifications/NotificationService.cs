using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Common;
using ProcureMind.Application.Notifications;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Notifications;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Notifications;

/// <summary>
/// Writes in-app notifications and one outbox row per recipient, then hands each row to
/// the configured transport. A transport failure is recorded on the row and never
/// reported as delivered.
/// </summary>
public class NotificationService : INotificationService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailSender _emailSender;
    private readonly ICurrentUser _currentUser;
    private readonly EmailOptions _options;

    public NotificationService(
        ProcureMindDbContext dbContext,
        UserManager<ApplicationUser> userManager,
        IEmailSender emailSender,
        ICurrentUser currentUser,
        IOptions<EmailOptions> options)
    {
        _dbContext = dbContext;
        _userManager = userManager;
        _emailSender = emailSender;
        _currentUser = currentUser;
        _options = options.Value;
    }

    public async Task NotifyApprovalRequiredAsync(
        PurchaseRequest request,
        ApprovalInstance instance,
        int stepNumber,
        CancellationToken cancellationToken = default)
    {
        var step = instance.Steps.SingleOrDefault(item => item.StepNumber == stepNumber);
        if (step is null)
        {
            return;
        }

        var recipients = await ResolveApproversAsync(
            step.RequiredRole,
            request.DepartmentId,
            request.RequesterId,
            cancellationToken);

        if (recipients.Count == 0)
        {
            return;
        }

        await DispatchAsync(
            recipients,
            NotificationTypes.ApprovalRequired,
            $"Approval needed: {request.RequestNumber}",
            $"{request.Title} ({request.CurrencyCode} {request.EstimatedTotal:N2}) is awaiting your approval. "
                + $"Step {stepNumber} of {instance.Steps.Count} requires the {step.RequiredRole} role.",
            nameof(PurchaseRequest),
            request.Id,
            cancellationToken);
    }

    public async Task NotifyApprovalDecidedAsync(
        PurchaseRequest request,
        ApprovalInstance instance,
        ApprovalDecision decision,
        CancellationToken cancellationToken = default)
    {
        var headline = decision.Decision switch
        {
            ApprovalDecisionType.Approved => $"Request {request.RequestNumber} approved",
            ApprovalDecisionType.Rejected => $"Request {request.RequestNumber} rejected",
            ApprovalDecisionType.ChangesRequested => $"Changes requested on {request.RequestNumber}",
            _ => $"Request {request.RequestNumber} updated"
        };

        var body = $"{request.Title} ({request.CurrencyCode} {request.EstimatedTotal:N2}). "
            + $"Decision: {decision.Decision}"
            + (string.IsNullOrWhiteSpace(decision.Comments) ? "." : $". Comments: {decision.Comments}");

        var requester = await _userManager.FindByIdAsync(request.RequesterId.ToString());
        if (requester is not null && requester.IsActive && requester.Id != decision.ApproverUserId)
        {
            await DispatchAsync(
                [requester],
                NotificationTypes.ApprovalDecided,
                headline,
                body,
                nameof(PurchaseRequest),
                request.Id,
                cancellationToken);
        }

        if (decision.Decision == ApprovalDecisionType.Approved
            && instance.Status == ApprovalInstanceStatus.Pending)
        {
            await NotifyApprovalRequiredAsync(request, instance, instance.CurrentStep, cancellationToken);
        }
    }

    public async Task<PagedResult<NotificationDto>> GetMineAsync(
        NotificationListQuery query,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var notifications = _dbContext.Notifications
            .AsNoTracking()
            .Where(notification => notification.UserId == userId);

        if (query.UnreadOnly)
        {
            notifications = notifications.Where(notification => !notification.IsRead);
        }

        var totalCount = await notifications.CountAsync(cancellationToken);
        var items = await notifications
            .OrderByDescending(notification => notification.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(notification => new NotificationDto(
                notification.Id,
                notification.Type,
                notification.Title,
                notification.Body,
                notification.RelatedEntityType,
                notification.RelatedEntityId,
                notification.IsRead,
                notification.CreatedAtUtc,
                notification.ReadAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<NotificationDto>(items, page, pageSize, totalCount);
    }

    public async Task MarkReadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var notification = await _dbContext.Notifications
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken)
            ?? throw new AppException("Notification not found.", 404);

        if (notification.IsRead)
        {
            return;
        }

        notification.IsRead = true;
        notification.ReadAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllReadAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        await _dbContext.Notifications
            .Where(notification => notification.UserId == userId && !notification.IsRead)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(notification => notification.IsRead, true)
                    .SetProperty(notification => notification.ReadAtUtc, DateTime.UtcNow),
                cancellationToken);
    }

    public Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        return _dbContext.Notifications
            .AsNoTracking()
            .CountAsync(notification => notification.UserId == userId && !notification.IsRead, cancellationToken);
    }

    public async Task SendPasswordResetAsync(
        string email,
        string? displayName,
        string resetLink,
        CancellationToken cancellationToken = default)
    {
        var message = new EmailMessage
        {
            ToAddress = email,
            ToName = displayName,
            Subject = "Reset your ProcureMind password",
            Body = "A password reset was requested for this account. "
                + $"Use this link to choose a new password: {resetLink}"
                + " If you did not request this, you can ignore this message.",
            Mode = _options.IsRealMode ? EmailMode.Real : EmailMode.Demo,
            Status = EmailStatus.Queued,
            RelatedEntityType = NotificationTypes.PasswordReset,
            AttemptCount = 1
        };

        _dbContext.EmailMessages.Add(message);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var result = await SendSafelyAsync(message, cancellationToken);
        message.ProviderMessageId = result.ProviderMessageId;

        if (result.Delivered)
        {
            message.Status = EmailStatus.Sent;
            message.SentAtUtc = DateTime.UtcNow;
            message.LastError = null;
        }
        else if (result.Error is not null)
        {
            message.Status = EmailStatus.Failed;
            message.LastError = Truncate(result.Error, 1000);
        }
        else
        {
            message.Status = EmailStatus.Simulated;
            message.LastError = null;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<EmailMessageDto>> GetOutboxAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
        {
            throw new AppException("Only administrators can inspect the email outbox.", 403);
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var outbox = _dbContext.EmailMessages.AsNoTracking();

        var totalCount = await outbox.CountAsync(cancellationToken);
        var items = await outbox
            .OrderByDescending(email => email.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(email => new EmailMessageDto(
                email.Id,
                email.ToAddress,
                email.ToName,
                email.Subject,
                email.Body,
                email.Mode,
                email.Status,
                email.RelatedEntityType,
                email.RelatedEntityId,
                email.ProviderMessageId,
                email.AttemptCount,
                email.LastError,
                email.CreatedAtUtc,
                email.SentAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<EmailMessageDto>(items, page, pageSize, totalCount);
    }

    public async Task NotifyApprovalEscalatedAsync(
        PurchaseRequest request,
        ApprovalInstance instance,
        int stepNumber,
        int hoursWaiting,
        CancellationToken cancellationToken = default)
    {
        var step = instance.Steps.SingleOrDefault(item => item.StepNumber == stepNumber);
        if (step is null)
        {
            return;
        }

        var roleRecipients = await ResolveApproversAsync(
            step.RequiredRole,
            request.DepartmentId,
            request.RequesterId,
            cancellationToken);

        var admins = await _userManager.GetUsersInRoleAsync(RoleNames.Admin);

        var recipients = roleRecipients
            .Concat(admins.Where(user => user.IsActive && user.Id != request.RequesterId))
            .GroupBy(user => user.Id)
            .Select(group => group.First())
            .Where(user => !string.IsNullOrWhiteSpace(user.Email))
            .ToList();

        if (recipients.Count == 0)
        {
            return;
        }

        await DispatchAsync(
            recipients,
            NotificationTypes.ApprovalEscalated,
            $"Approval overdue: {request.RequestNumber}",
            $"{request.Title} ({request.CurrencyCode} {request.EstimatedTotal:N2}) has waited {hoursWaiting} hours "
                + $"at step {stepNumber} of {instance.Steps.Count}, which requires the {step.RequiredRole} role. "
                + "Approve, reject or delegate the step.",
            nameof(PurchaseRequest),
            request.Id,
            cancellationToken);
    }

    public async Task<int> SendDailyDigestsAsync(CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var instances = await _dbContext.ApprovalInstances
            .AsNoTracking()
            .Include(instance => instance.Steps)
            .Where(instance => instance.Status == ApprovalInstanceStatus.Pending)
            .ToListAsync(cancellationToken);

        var requestIds = instances.Select(instance => instance.PurchaseRequestId).Distinct().ToList();
        var requests = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(request => requestIds.Contains(request.Id))
            .ToDictionaryAsync(request => request.Id, cancellationToken);

        var overdueInvoices = await _dbContext.Invoices
            .AsNoTracking()
            .Include(invoice => invoice.Payments)
            .Where(invoice => invoice.DueDate != null && invoice.DueDate < today
                && (invoice.Status == InvoiceStatus.ApprovedForPayment
                    || invoice.Status == InvoiceStatus.PartiallyPaid))
            .ToListAsync(cancellationToken);

        var overdueCount = overdueInvoices.Count(invoice =>
            invoice.GrandTotal - invoice.Payments.Sum(payment => payment.Amount) > 0);

        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(user => user.IsActive && user.NotifyDailyDigest && user.Email != null)
            .ToListAsync(cancellationToken);

        var sent = 0;

        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            var isManager = roles.Contains(RoleNames.DepartmentManager);
            var seesFinance = roles.Contains(RoleNames.FinanceOfficer) || roles.Contains(RoleNames.Admin);

            var waiting = instances.Count(instance =>
            {
                var step = instance.Steps.SingleOrDefault(item => item.StepNumber == instance.CurrentStep);
                if (step is null || !roles.Contains(step.RequiredRole, StringComparer.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (!requests.TryGetValue(instance.PurchaseRequestId, out var request))
                {
                    return false;
                }

                return !isManager || request.DepartmentId == user.DepartmentId;
            });

            var overdue = seesFinance ? overdueCount : 0;

            if (waiting == 0 && overdue == 0)
            {
                continue;
            }

            var body = $"Good morning {user.FirstName}," + Environment.NewLine + Environment.NewLine
                + $"Approvals waiting on you: {waiting}" + Environment.NewLine
                + $"Overdue invoices: {overdue}" + Environment.NewLine + Environment.NewLine
                + "Open ProcureMind AI to clear them.";

            await DispatchAsync(
                [user],
                NotificationTypes.DailyDigest,
                "Your daily procurement digest",
                body,
                "Digest",
                user.Id,
                cancellationToken);

            sent += 1;
        }

        return sent;
    }

    public EmailModeDto GetEmailMode() =>
        _options.IsRealMode && _options.HasCredentials
            ? new EmailModeDto("REAL", true)
            : new EmailModeDto("DEMO", false);

    private async Task<List<ApplicationUser>> ResolveApproversAsync(
        string requiredRole,
        Guid departmentId,
        Guid requesterId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var users = await _userManager.GetUsersInRoleAsync(requiredRole);

        return users
            .Where(user => user.IsActive
                && user.Id != requesterId
                && !string.IsNullOrWhiteSpace(user.Email)
                && (requiredRole != RoleNames.DepartmentManager || user.DepartmentId == departmentId))
            .ToList();
    }

    private async Task DispatchAsync(
        IReadOnlyCollection<ApplicationUser> recipients,
        string type,
        string title,
        string body,
        string relatedEntityType,
        Guid relatedEntityId,
        CancellationToken cancellationToken)
    {
        var mode = _options.IsRealMode ? EmailMode.Real : EmailMode.Demo;
        var outbox = new List<EmailMessage>();

        foreach (var recipient in recipients)
        {
            _dbContext.Notifications.Add(new Notification
            {
                UserId = recipient.Id,
                Type = type,
                Title = title,
                Body = body,
                RelatedEntityType = relatedEntityType,
                RelatedEntityId = relatedEntityId
            });

            // The in-app row is always written; the user's preference only governs email.
            var wantsEmail = type switch
            {
                NotificationTypes.ApprovalRequired
                    or NotificationTypes.ApprovalDecided
                    or NotificationTypes.ApprovalEscalated => recipient.NotifyApprovalEmails,
                NotificationTypes.InvoiceOverdue => recipient.NotifyOverdueEmails,
                NotificationTypes.DailyDigest => recipient.NotifyDailyDigest,
                _ => true
            };

            if (!wantsEmail)
            {
                continue;
            }

            var email = new EmailMessage
            {
                ToAddress = recipient.Email ?? string.Empty,
                ToName = $"{recipient.FirstName} {recipient.LastName}".Trim(),
                Subject = title,
                Body = body,
                Mode = mode,
                Status = EmailStatus.Queued,
                RelatedEntityType = relatedEntityType,
                RelatedEntityId = relatedEntityId,
                AttemptCount = 1
            };

            _dbContext.EmailMessages.Add(email);
            outbox.Add(email);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        foreach (var email in outbox)
        {
            var result = await SendSafelyAsync(email, cancellationToken);

            email.ProviderMessageId = result.ProviderMessageId;

            if (result.Delivered)
            {
                email.Status = EmailStatus.Sent;
                email.SentAtUtc = DateTime.UtcNow;
                email.LastError = null;
            }
            else if (result.Error is not null)
            {
                email.Status = EmailStatus.Failed;
                email.LastError = Truncate(result.Error, 1000);
            }
            else
            {
                email.Status = EmailStatus.Simulated;
                email.LastError = null;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task<EmailSendResult> SendSafelyAsync(
        EmailMessage email,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _emailSender.SendAsync(
                new EmailEnvelope(email.ToAddress, email.ToName, email.Subject, email.Body),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new EmailSendResult(false, null, exception.Message);
        }
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
