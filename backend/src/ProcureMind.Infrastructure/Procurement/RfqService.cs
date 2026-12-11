using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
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

public class RfqService : IRfqService
{
    private static readonly string[] GlobalReadRoles =
    [
        RoleNames.Admin,
        RoleNames.ProcurementOfficer,
        RoleNames.FinanceOfficer
    ];

    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;
    private readonly IEmailSender _emailSender;
    private readonly IFileStorage _fileStorage;
    private readonly IRfqDocumentGenerator _documentGenerator;
    private readonly ILogger<RfqService> _logger;
    private readonly EmailOptions _emailOptions;

    public RfqService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService,
        IEmailSender emailSender,
        IFileStorage fileStorage,
        IRfqDocumentGenerator documentGenerator,
        ILogger<RfqService> logger,
        IOptions<EmailOptions> emailOptions)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
        _emailSender = emailSender;
        _fileStorage = fileStorage;
        _documentGenerator = documentGenerator;
        _logger = logger;
        _emailOptions = emailOptions.Value;
    }

    public async Task<PagedResult<RfqSummaryDto>> GetPagedAsync(
        RfqListQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<Rfq> rfqs = _dbContext.Rfqs.AsNoTracking();

        if (!CanViewAll)
        {
            var userId = RequireUserId();
            if (_currentUser.IsInRole(RoleNames.DepartmentManager))
            {
                var departmentId = await GetMyDepartmentIdAsync(userId, cancellationToken);
                rfqs = rfqs.Where(rfq => _dbContext.PurchaseRequests.Any(request =>
                    request.Id == rfq.PurchaseRequestId
                    && (request.RequesterId == userId
                        || (departmentId != null && request.DepartmentId == departmentId))));
            }
            else
            {
                rfqs = rfqs.Where(rfq => _dbContext.PurchaseRequests.Any(request =>
                    request.Id == rfq.PurchaseRequestId && request.RequesterId == userId));
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ParseStatus(query.Status);
            rfqs = rfqs.Where(rfq => rfq.Status == status);
        }

        if (query.PurchaseRequestId is not null)
        {
            rfqs = rfqs.Where(rfq => rfq.PurchaseRequestId == query.PurchaseRequestId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rfqs = rfqs.Where(rfq => rfq.RfqNumber.Contains(search)
                || _dbContext.PurchaseRequests.Any(request =>
                    request.Id == rfq.PurchaseRequestId
                    && (request.RequestNumber.Contains(search) || request.Title.Contains(search))));
        }

        var joined = from rfq in rfqs
                     join request in _dbContext.PurchaseRequests on rfq.PurchaseRequestId equals request.Id
                     select new
                     {
                         Rfq = rfq,
                         request.RequestNumber,
                         request.Title
                     };

        joined = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            "rfqnumber" => query.SortDescending
                ? joined.OrderByDescending(x => x.Rfq.RfqNumber)
                : joined.OrderBy(x => x.Rfq.RfqNumber),
            "closingdate" => query.SortDescending
                ? joined.OrderByDescending(x => x.Rfq.ClosingDate)
                : joined.OrderBy(x => x.Rfq.ClosingDate),
            "status" => query.SortDescending
                ? joined.OrderByDescending(x => x.Rfq.Status)
                : joined.OrderBy(x => x.Rfq.Status),
            _ => query.SortDescending
                ? joined.OrderByDescending(x => x.Rfq.CreatedAtUtc)
                : joined.OrderBy(x => x.Rfq.CreatedAtUtc)
        };

        var totalCount = await joined.CountAsync(cancellationToken);
        var items = await joined
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new RfqSummaryDto(
                x.Rfq.Id,
                x.Rfq.RfqNumber,
                x.Rfq.PurchaseRequestId,
                x.RequestNumber,
                x.Title,
                x.Rfq.CurrencyCode,
                x.Rfq.IssueDate,
                x.Rfq.ClosingDate,
                x.Rfq.Status,
                x.Rfq.Vendors.Count,
                x.Rfq.Items.Sum(item => (decimal?)item.EstimatedLineTotal) ?? 0m,
                x.Rfq.CreatedAtUtc,
                x.Rfq.IssuedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<RfqSummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task<RfqDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var rfq = await QueryWithDetails()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        await EnsureCanViewAsync(rfq, cancellationToken);
        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> CreateAsync(
        CreateRfqRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var purchaseRequest = await _dbContext.PurchaseRequests
            .Include(entity => entity.Items)
            .SingleOrDefaultAsync(entity => entity.Id == request.PurchaseRequestId, cancellationToken)
            ?? throw new AppException("Purchase request not found.", 404);

        RfqRules.EnsureRequestCanBeSourced(purchaseRequest.Status);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var issueDate = today;
        var closingDate = request.ClosingDate ?? today.AddDays(14);
        RfqRules.EnsureClosingDate(issueDate, closingDate, today);

        var rfq = new Rfq
        {
            RfqNumber = await NextRfqNumberAsync(cancellationToken),
            PurchaseRequestId = purchaseRequest.Id,
            IssueDate = issueDate,
            ClosingDate = closingDate,
            CurrencyCode = purchaseRequest.CurrencyCode,
            Description = TrimToNull(request.Description),
            Status = RfqStatus.Draft,
            CreatedByUserId = userId
        };

        foreach (var item in purchaseRequest.Items.OrderBy(item => item.CreatedAtUtc))
        {
            var snapshot = new RfqItem
            {
                RfqId = rfq.Id,
                SourcePurchaseRequestItemId = item.Id,
                Description = string.IsNullOrWhiteSpace(item.Description)
                    ? item.ItemName
                    : $"{item.ItemName} — {item.Description}",
                Quantity = item.Quantity,
                UnitOfMeasure = item.UnitOfMeasure,
                TargetUnitPrice = item.EstimatedUnitPrice,
                EstimatedLineTotal = item.EstimatedLineTotal
            };

            rfq.Items.Add(snapshot);
            _dbContext.RfqItems.Add(snapshot);
        }

        if (request.VendorIds is { Count: > 0 })
        {
            foreach (var vendorId in request.VendorIds.Distinct())
            {
                var vendor = await LoadVendorAsync(vendorId, cancellationToken);
                AddInvitation(rfq, vendor, allowInactive: false);
            }
        }

        _dbContext.Rfqs.Add(rfq);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.Created",
            nameof(Rfq),
            rfq.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                rfq.RfqNumber,
                rfq.PurchaseRequestId,
                rfq.ClosingDate,
                rfq.CurrencyCode,
                ItemCount = rfq.Items.Count,
                VendorCount = rfq.Vendors.Count
            })), cancellationToken);

        var created = await QueryWithDetails()
            .AsNoTracking()
            .SingleAsync(x => x.Id == rfq.Id, cancellationToken);

        return await MapDetailAsync(created, cancellationToken);
    }

    public async Task<RfqDto> AddVendorAsync(
        Guid id,
        AddRfqVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        RfqRules.EnsureDraft(rfq.Status, "changed");

        if (rfq.Vendors.Any(invitation => invitation.VendorId == request.VendorId))
        {
            throw new AppException("That vendor is already invited to this RFQ.", 409);
        }

        var vendor = await LoadVendorAsync(request.VendorId, cancellationToken);
        AddInvitation(rfq, vendor, request.AllowInactive);

        rfq.UpdatedAtUtc = DateTime.UtcNow;
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.VendorInvited",
            nameof(Rfq),
            rfq.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                VendorId = vendor.Id,
                vendor.VendorCode,
                vendor.LegalName,
                VendorStatus = vendor.Status.ToString(),
                Override = request.AllowInactive
            }),
            Reason: TrimToNull(request.Reason)), cancellationToken);

        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> RemoveVendorAsync(
        Guid id,
        Guid vendorId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        RfqRules.EnsureDraft(rfq.Status, "changed");

        var invitation = rfq.Vendors.SingleOrDefault(item => item.VendorId == vendorId)
            ?? throw new AppException("That vendor is not invited to this RFQ.", 404);

        rfq.Vendors.Remove(invitation);
        _dbContext.RfqVendors.Remove(invitation);
        rfq.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.VendorRemoved",
            nameof(Rfq),
            rfq.Id,
            BeforeJson: JsonSerializer.Serialize(new { VendorId = vendorId })), cancellationToken);

        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> IssueAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        RfqRules.EnsureDraft(rfq.Status, "issued");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        RfqRules.EnsureCanIssue(rfq.Vendors.Count, rfq.ClosingDate, today);

        var now = DateTime.UtcNow;
        rfq.Status = RfqStatus.Issued;
        rfq.IssuedAtUtc = now;
        rfq.UpdatedAtUtc = now;

        var purchaseRequest = await _dbContext.PurchaseRequests
            .Include(entity => entity.StatusHistory)
            .SingleAsync(entity => entity.Id == rfq.PurchaseRequestId, cancellationToken);

        if (purchaseRequest.Status == PurchaseRequestStatus.Approved)
        {
            var history = new PurchaseRequestStatusHistory
            {
                PurchaseRequestId = purchaseRequest.Id,
                FromStatus = purchaseRequest.Status,
                ToStatus = PurchaseRequestStatus.InSourcing,
                ChangedByUserId = userId,
                Comment = $"Sourcing started with RFQ {rfq.RfqNumber}"
            };

            purchaseRequest.StatusHistory.Add(history);
            _dbContext.PurchaseRequestStatusHistory.Add(history);

            purchaseRequest.Status = PurchaseRequestStatus.InSourcing;
            purchaseRequest.UpdatedAtUtc = now;
        }

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.Issued",
            nameof(Rfq),
            rfq.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                rfq.RfqNumber,
                rfq.ClosingDate,
                VendorCount = rfq.Vendors.Count,
                PurchaseRequestId = rfq.PurchaseRequestId
            })), cancellationToken);

        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> CloseAsync(
        Guid id,
        CloseRfqRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        if (rfq.Status is not (RfqStatus.Issued
            or RfqStatus.ResponsesReceived
            or RfqStatus.UnderEvaluation))
        {
            throw new AppException("Only an issued RFQ can be closed.", 409);
        }

        var previousStatus = rfq.Status;
        rfq.Status = RfqStatus.Closed;
        rfq.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.Closed",
            nameof(Rfq),
            rfq.Id,
            BeforeJson: JsonSerializer.Serialize(new { Status = previousStatus }),
            AfterJson: JsonSerializer.Serialize(new { Status = rfq.Status }),
            Reason: TrimToNull(request.Reason)), cancellationToken);

        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> CancelAsync(
        Guid id,
        CancelRfqRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        if (rfq.Status is not (RfqStatus.Draft or RfqStatus.Issued))
        {
            throw new AppException("Only a draft or issued RFQ can be cancelled.", 409);
        }

        var previousStatus = rfq.Status;
        rfq.Status = RfqStatus.Cancelled;
        rfq.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.Cancelled",
            nameof(Rfq),
            rfq.Id,
            BeforeJson: JsonSerializer.Serialize(new { Status = previousStatus }),
            AfterJson: JsonSerializer.Serialize(new { Status = rfq.Status }),
            Reason: TrimToNull(request.Reason)), cancellationToken);

        return await MapDetailAsync(rfq, cancellationToken);
    }

    public async Task<RfqDto> SendAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        if (rfq.Status is not (RfqStatus.Issued or RfqStatus.ResponsesReceived or RfqStatus.UnderEvaluation))
        {
            throw new AppException("Only an issued RFQ can be sent.", 409);
        }

        if (rfq.Vendors.Count == 0)
        {
            throw new AppException("At least one vendor must be invited before sending.", 409);
        }

        var mode = _emailOptions.IsRealMode ? RfqCommunicationMode.Email : RfqCommunicationMode.Demo;
        var subject = $"Request for Quotation {rfq.RfqNumber}";

        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == rfq.PurchaseRequestId)
            .Select(entity => new { entity.Title, entity.CurrencyCode })
            .SingleAsync(cancellationToken);

        var requirements = BuildRequirements(rfq);
        var attachments = await BuildPdfAttachmentsAsync(rfq, cancellationToken);

        foreach (var invitation in rfq.Vendors)
        {
            var vendor = await _dbContext.Vendors
                .AsNoTracking()
                .SingleAsync(v => v.Id == invitation.VendorId, cancellationToken);

            var body = BuildInvitationBody(rfq, request.Title, vendor.LegalName, requirements);

            var communication = new RfqCommunication
            {
                RfqId = rfq.Id,
                RfqVendorId = invitation.Id,
                Mode = mode,
                Status = RfqCommunicationStatus.Queued,
                Recipient = vendor.Email,
                Subject = subject,
                AttemptCount = 1
            };
            _dbContext.RfqCommunications.Add(communication);
            await _dbContext.SaveChangesAsync(cancellationToken);

            var result = await SendSafelyAsync(
                vendor.Email, vendor.LegalName, subject, body, attachments, cancellationToken);
            communication.ProviderMessageId = result.ProviderMessageId;
            if (result.Delivered)
            {
                communication.Status = RfqCommunicationStatus.Sent;
                communication.SentAtUtc = DateTime.UtcNow;
                communication.LastError = null;
                invitation.CommunicationStatus = RfqCommunicationStatus.Sent;
                invitation.SentAtUtc = DateTime.UtcNow;
            }
            else if (result.Error is not null)
            {
                communication.Status = RfqCommunicationStatus.Failed;
                communication.LastError = Truncate(result.Error, 1000);
                invitation.CommunicationStatus = RfqCommunicationStatus.Failed;
            }
            else
            {
                communication.Status = RfqCommunicationStatus.Simulated;
                communication.SentAtUtc = DateTime.UtcNow;
                communication.LastError = null;
                invitation.CommunicationStatus = RfqCommunicationStatus.Simulated;
                invitation.SentAtUtc = DateTime.UtcNow;
            }
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        rfq.UpdatedAtUtc = DateTime.UtcNow;
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.Sent",
            nameof(Rfq),
            rfq.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                rfq.RfqNumber,
                VendorCount = rfq.Vendors.Count,
                Mode = mode.ToString()
            })), cancellationToken);

        var refreshed = await QueryWithDetails()
            .AsNoTracking()
            .SingleAsync(x => x.Id == rfq.Id, cancellationToken);

        return await MapDetailAsync(refreshed, cancellationToken);
    }

    public async Task<RfqDto> RetryCommunicationAsync(
        Guid rfqId,
        Guid communicationId,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var rfq = await QueryWithDetails()
            .SingleOrDefaultAsync(x => x.Id == rfqId, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        var communication = await _dbContext.RfqCommunications
            .SingleOrDefaultAsync(item => item.Id == communicationId && item.RfqId == rfqId, cancellationToken)
            ?? throw new AppException("Communication not found.", 404);

        if (communication.Status is not RfqCommunicationStatus.Failed)
        {
            throw new AppException("Only failed communications can be retried.", 409);
        }

        var invitation = rfq.Vendors.SingleOrDefault(item => item.Id == communication.RfqVendorId);
        var vendor = invitation is null
            ? null
            : await _dbContext.Vendors.AsNoTracking().SingleOrDefaultAsync(v => v.Id == invitation.VendorId, cancellationToken);

        communication.AttemptCount += 1;
        communication.Status = RfqCommunicationStatus.Queued;
        await _dbContext.SaveChangesAsync(cancellationToken);

        var result = await SendSafelyAsync(
            communication.Recipient,
            vendor?.LegalName,
            communication.Subject,
            $"Retry of RFQ {rfq.RfqNumber}.",
            await BuildPdfAttachmentsAsync(rfq, cancellationToken),
            cancellationToken);

        communication.ProviderMessageId = result.ProviderMessageId;
        if (result.Delivered)
        {
            communication.Status = RfqCommunicationStatus.Sent;
            communication.SentAtUtc = DateTime.UtcNow;
            communication.LastError = null;
            if (invitation is not null)
            {
                invitation.CommunicationStatus = RfqCommunicationStatus.Sent;
                invitation.SentAtUtc = DateTime.UtcNow;
            }
        }
        else if (result.Error is not null)
        {
            communication.Status = RfqCommunicationStatus.Failed;
            communication.LastError = Truncate(result.Error, 1000);
            if (invitation is not null)
            {
                invitation.CommunicationStatus = RfqCommunicationStatus.Failed;
            }
        }
        else
        {
            communication.Status = RfqCommunicationStatus.Simulated;
            communication.SentAtUtc = DateTime.UtcNow;
            communication.LastError = null;
            if (invitation is not null)
            {
                invitation.CommunicationStatus = RfqCommunicationStatus.Simulated;
                invitation.SentAtUtc = DateTime.UtcNow;
            }
        }

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Rfq.CommunicationRetried",
            nameof(Rfq),
            rfq.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                CommunicationId = communication.Id,
                communication.Status
            })), cancellationToken);

        var refreshed = await QueryWithDetails()
            .AsNoTracking()
            .SingleAsync(x => x.Id == rfq.Id, cancellationToken);

        return await MapDetailAsync(refreshed, cancellationToken);
    }

    public async Task<RfqPdfResult> GetPdfAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();
        var rfq = await QueryWithDetails()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("RFQ not found.", 404);

        await EnsureCanViewAsync(rfq, cancellationToken);

        // Reuse only a document rendered by the current layout, so a branding change is
        // picked up instead of serving the PDF cached by an older version.
        const string pdfVersion = "v3";
        var existing = rfq.Documents
            .Where(document => document.StorageKey.Contains($"/{pdfVersion}/"))
            .OrderByDescending(document => document.CreatedAtUtc)
            .FirstOrDefault();
        if (existing is not null && _fileStorage.Exists(existing.StorageKey))
        {
            var existingStream = await _fileStorage.OpenReadAsync(existing.StorageKey, cancellationToken);
            if (existingStream is not null)
            {
                return new RfqPdfResult(existingStream, existing.ContentType, $"{rfq.RfqNumber}.pdf");
            }
        }

        string storageKey;
        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == rfq.PurchaseRequestId)
            .Select(entity => new { entity.RequestNumber, entity.Title })
            .SingleAsync(cancellationToken);

        var creatorName = await _dbContext.Users
            .Where(user => user.Id == rfq.CreatedByUserId)
            .Select(user => user.FirstName + " " + user.LastName)
            .SingleOrDefaultAsync(cancellationToken)
            ?? string.Empty;

        var context = new RfqDocumentContext(
            rfq.RfqNumber,
            request.RequestNumber,
            request.Title,
            rfq.CurrencyCode,
            rfq.IssueDate,
            rfq.ClosingDate,
            rfq.Description,
            creatorName,
            rfq.Items.OrderBy(i => i.CreatedAtUtc).Select(i => new RfqItemDto(
                i.Id, i.SourcePurchaseRequestItemId, i.Description, i.Quantity, i.UnitOfMeasure, i.TargetUnitPrice, i.EstimatedLineTotal)).ToList(),
            rfq.Vendors.Select(v => new RfqVendorDto(v.Id, v.VendorId, string.Empty, string.Empty, string.Empty, default, v.CommunicationStatus, v.SentAtUtc, v.ResponseReceivedAtUtc)).ToList());

        // vendors need names; rehydrate
        var vendorIds = rfq.Vendors.Select(v => v.VendorId).ToList();
        var vendors = await _dbContext.Vendors.AsNoTracking().Where(v => vendorIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, cancellationToken);
        var vendorDtos = rfq.Vendors.Select(v =>
        {
            var vendor = vendors.GetValueOrDefault(v.VendorId);
            return new RfqVendorDto(
                v.Id,
                v.VendorId,
                vendor?.VendorCode ?? string.Empty,
                vendor?.LegalName ?? "Unknown vendor",
                vendor?.Email ?? string.Empty,
                vendor?.Status ?? Domain.Procurement.VendorStatus.Blocked,
                v.CommunicationStatus,
                v.SentAtUtc,
                v.ResponseReceivedAtUtc);
        }).ToList();

        var finalContext = context with { Vendors = vendorDtos };

        var bytes = await _documentGenerator.GenerateAsync(finalContext, cancellationToken);
        storageKey = $"rfqs/{rfq.Id}/{pdfVersion}/rfq-{rfq.RfqNumber}.pdf";
        await _fileStorage.StoreAsync(storageKey, new MemoryStream(bytes), "application/pdf", cancellationToken);

        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var document = new RfqDocument
        {
            RfqId = rfq.Id,
            StorageKey = storageKey,
            ContentType = "application/pdf",
            FileSize = bytes.Length,
            Sha256Hash = hash
        };
        _dbContext.RfqDocuments.Add(document);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var stream = await _fileStorage.OpenReadAsync(storageKey, cancellationToken)
            ?? throw new AppException("Generated PDF could not be read.", 500);

        return new RfqPdfResult(stream, "application/pdf", $"{rfq.RfqNumber}.pdf");
    }

    public async Task<PagedResult<RfqVendorHistoryItemDto>> GetVendorHistoryAsync(
        Guid vendorId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        RequireUserId();

        var vendorExists = await _dbContext.Vendors
            .AnyAsync(vendor => vendor.Id == vendorId, cancellationToken);

        if (!vendorExists)
        {
            throw new AppException("Vendor not found.", 404);
        }

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var invitations = _dbContext.RfqVendors
            .AsNoTracking()
            .Where(invitation => invitation.VendorId == vendorId);

        var joined = from invitation in invitations
                     join rfq in _dbContext.Rfqs on invitation.RfqId equals rfq.Id
                     orderby rfq.CreatedAtUtc descending
                     select new RfqVendorHistoryItemDto(
                         rfq.Id,
                         rfq.RfqNumber,
                         rfq.Status,
                         rfq.CurrencyCode,
                         rfq.ClosingDate,
                         invitation.CreatedAtUtc,
                         invitation.CommunicationStatus);

        var totalCount = await joined.CountAsync(cancellationToken);
        var items = await joined
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<RfqVendorHistoryItemDto>(items, page, pageSize, totalCount);
    }

    private IQueryable<Rfq> QueryWithDetails() =>
        _dbContext.Rfqs
            .Include(rfq => rfq.Items)
            .Include(rfq => rfq.Vendors)
            .Include(rfq => rfq.Communications)
            .Include(rfq => rfq.Documents);

    private bool CanViewAll => GlobalReadRoles.Any(_currentUser.IsInRole);

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private async Task<Guid?> GetMyDepartmentIdAsync(Guid userId, CancellationToken cancellationToken) =>
        await _dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.DepartmentId)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task EnsureCanViewAsync(Rfq rfq, CancellationToken cancellationToken)
    {
        var userId = RequireUserId();

        if (CanViewAll)
        {
            return;
        }

        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Id == rfq.PurchaseRequestId, cancellationToken)
            ?? throw new AppException("The source purchase request for this RFQ no longer exists.", 409);

        if (request.RequesterId == userId)
        {
            return;
        }

        if (_currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            var departmentId = await GetMyDepartmentIdAsync(userId, cancellationToken);
            if (departmentId is not null && departmentId == request.DepartmentId)
            {
                return;
            }
        }

        throw new AppException("You do not have access to this RFQ.", 403);
    }

    private async Task<Vendor> LoadVendorAsync(Guid vendorId, CancellationToken cancellationToken) =>
        await _dbContext.Vendors
            .SingleOrDefaultAsync(vendor => vendor.Id == vendorId, cancellationToken)
        ?? throw new AppException("Vendor not found.", 404);

    private void AddInvitation(Rfq rfq, Vendor vendor, bool allowInactive)
    {
        var eligibilityError = RfqRules.VendorEligibilityError(vendor.Status, allowInactive);
        if (eligibilityError is not null)
        {
            throw new AppException(eligibilityError, 409);
        }

        var invitation = new RfqVendor
        {
            RfqId = rfq.Id,
            VendorId = vendor.Id
        };

        rfq.Vendors.Add(invitation);
        _dbContext.RfqVendors.Add(invitation);
    }

    private async Task<string> NextRfqNumberAsync(CancellationToken cancellationToken)
    {
        var prefix = RfqNumbering.BuildPrefix(DateTime.UtcNow.Year);

        var numbers = await _dbContext.Rfqs
            .AsNoTracking()
            .Where(rfq => rfq.RfqNumber.StartsWith(prefix))
            .Select(rfq => rfq.RfqNumber)
            .ToListAsync(cancellationToken);

        return RfqNumbering.NextNumber(numbers, DateTime.UtcNow.Year);
    }

    private async Task<RfqDto> MapDetailAsync(Rfq rfq, CancellationToken cancellationToken)
    {
        var request = await _dbContext.PurchaseRequests
            .AsNoTracking()
            .Where(entity => entity.Id == rfq.PurchaseRequestId)
            .Select(entity => new { entity.RequestNumber, entity.Title })
            .SingleOrDefaultAsync(cancellationToken);

        var creatorName = await _dbContext.Users
            .Where(user => user.Id == rfq.CreatedByUserId)
            .Select(user => user.FirstName + " " + user.LastName)
            .SingleOrDefaultAsync(cancellationToken)
            ?? string.Empty;

        var vendorIds = rfq.Vendors.Select(invitation => invitation.VendorId).ToList();
        var vendors = new Dictionary<Guid, Vendor>();
        if (vendorIds.Count > 0)
        {
            vendors = await _dbContext.Vendors
                .AsNoTracking()
                .Where(vendor => vendorIds.Contains(vendor.Id))
                .ToDictionaryAsync(vendor => vendor.Id, cancellationToken);
        }

        var items = rfq.Items
            .OrderBy(item => item.CreatedAtUtc)
            .Select(item => new RfqItemDto(
                item.Id,
                item.SourcePurchaseRequestItemId,
                item.Description,
                item.Quantity,
                item.UnitOfMeasure,
                item.TargetUnitPrice,
                item.EstimatedLineTotal))
            .ToList();

        var invitations = rfq.Vendors
            .OrderBy(invitation => invitation.CreatedAtUtc)
            .Select(invitation =>
            {
                var vendor = vendors.GetValueOrDefault(invitation.VendorId);
                return new RfqVendorDto(
                    invitation.Id,
                    invitation.VendorId,
                    vendor?.VendorCode ?? string.Empty,
                    vendor?.LegalName ?? "Unknown vendor",
                    vendor?.Email ?? string.Empty,
                    vendor?.Status ?? VendorStatus.Blocked,
                    invitation.CommunicationStatus,
                    invitation.SentAtUtc,
                    invitation.ResponseReceivedAtUtc);
            })
            .ToList();

        var vendorNames = vendors.ToDictionary(entry => entry.Key, entry => entry.Value.LegalName);

        var communications = rfq.Communications
            .OrderByDescending(communication => communication.CreatedAtUtc)
            .Select(communication => new RfqCommunicationDto(
                communication.Id,
                communication.RfqVendorId,
                communication.RfqVendorId is Guid id
                    ? vendorNames.GetValueOrDefault(
                        rfq.Vendors.FirstOrDefault(item => item.Id == id)?.VendorId ?? Guid.Empty)
                    : null,
                communication.Mode,
                communication.Status,
                communication.Recipient,
                communication.Subject,
                communication.AttemptCount,
                communication.LastError,
                communication.CreatedAtUtc,
                communication.SentAtUtc))
            .ToList();

        var documents = rfq.Documents
            .OrderByDescending(document => document.CreatedAtUtc)
            .Select(document => new RfqDocumentDto(
                document.Id,
                document.ContentType,
                document.FileSize,
                document.CreatedAtUtc))
            .ToList();

        return new RfqDto(
            rfq.Id,
            rfq.RfqNumber,
            rfq.PurchaseRequestId,
            request?.RequestNumber ?? string.Empty,
            request?.Title ?? string.Empty,
            rfq.CurrencyCode,
            rfq.Description,
            rfq.IssueDate,
            rfq.ClosingDate,
            rfq.Status,
            rfq.CreatedByUserId,
            creatorName,
            rfq.CreatedAtUtc,
            rfq.IssuedAtUtc,
            items,
            invitations,
            communications,
            documents);
    }

    private static RfqStatus ParseStatus(string status)
    {
        try
        {
            return EnumWire.FromWire<RfqStatus>(status);
        }
        catch (ArgumentException)
        {
            throw new AppException($"Unknown RFQ status '{status}'.");
        }
    }

    /// <summary>
    /// Plain-text invitation that states the RFQ terms and every requested line item,
    /// so the vendor can quote without a separate document.
    /// </summary>
    private static string BuildInvitationBody(
        Rfq rfq,
        string requestTitle,
        string vendorName,
        string requirements)
    {
        var lines = new List<string>
        {
            string.IsNullOrWhiteSpace(vendorName) ? "Hello," : $"Dear {vendorName},",
            string.Empty,
            $"Please submit a quotation for RFQ {rfq.RfqNumber} — {requestTitle}.",
            string.Empty,
            $"Closing date: {rfq.ClosingDate:yyyy-MM-dd}",
            $"Currency: {rfq.CurrencyCode}"
        };

        if (!string.IsNullOrWhiteSpace(rfq.Description))
        {
            lines.Add($"Scope: {rfq.Description.Trim()}");
        }

        lines.Add(string.Empty);
        lines.Add("Requirements:");
        lines.Add(requirements);
        lines.Add(string.Empty);
        lines.Add(
            "Please state unit prices, the total price, delivery time, warranty, payment terms "
            + "and how long the quotation remains valid.");
        lines.Add(string.Empty);
        lines.Add("Thank you,");
        lines.Add("Procurement Team");

        return string.Join(Environment.NewLine, lines);
    }

    private static string BuildRequirements(Rfq rfq)
    {
        var items = rfq.Items.OrderBy(item => item.CreatedAtUtc).ToList();
        if (items.Count == 0)
        {
            return "  (No line items were recorded for this RFQ.)";
        }

        return string.Join(
            Environment.NewLine,
            items.Select((item, index) =>
            {
                var target = item.TargetUnitPrice > 0
                    ? $" (target unit price {item.TargetUnitPrice:0.##} {rfq.CurrencyCode})"
                    : string.Empty;

                return $"  {index + 1}. {item.Description} — {item.Quantity:0.##} "
                    + $"{item.UnitOfMeasure}{target}";
            }));
    }

    /// <summary>
    /// The RFQ PDF travels with every invitation, so the vendor receives the same
    /// document the buyer downloaded. Failure to render never blocks the email.
    /// </summary>
    private async Task<IReadOnlyList<EmailAttachment>?> BuildPdfAttachmentsAsync(
        Rfq rfq,
        CancellationToken cancellationToken)
    {
        try
        {
            var pdf = await GetPdfAsync(rfq.Id, cancellationToken);
            using var buffer = new MemoryStream();
            await pdf.Stream.CopyToAsync(buffer, cancellationToken);
            await pdf.Stream.DisposeAsync();

            return [new EmailAttachment($"RFQ-{rfq.RfqNumber}.pdf", "application/pdf", buffer.ToArray())];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Could not attach the RFQ PDF for {RfqNumber}", rfq.RfqNumber);
            return null;
        }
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

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];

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
            throw new AppException("The RFQ was modified by another user. Reload it and try again.", 409);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new AppException(
                "A unique constraint was violated. Reload the RFQ and try again.", 409);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException sql && sql.Number is 2601 or 2627;
}
