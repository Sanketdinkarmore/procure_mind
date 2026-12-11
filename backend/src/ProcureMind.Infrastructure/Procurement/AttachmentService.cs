using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Identity;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

/// <summary>
/// Supporting documents for purchase requests and goods receipts. Files live in the
/// configured object store; only metadata is kept in the database.
/// </summary>
public sealed class AttachmentService : IAttachmentService
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "application/pdf",
        "image/png",
        "image/jpeg",
        "image/webp",
        "text/plain",
        "text/csv",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.ms-excel",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
    };

    private readonly ProcureMindDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly ICurrentUser _currentUser;

    public AttachmentService(
        ProcureMindDbContext dbContext,
        IFileStorage fileStorage,
        ICurrentUser currentUser)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _currentUser = currentUser;
    }

    public async Task<AttachmentListDto> ListAsync(
        string ownerType,
        Guid ownerId,
        CancellationToken cancellationToken = default)
    {
        var normalised = NormaliseOwner(ownerType);
        await EnsureCanViewAsync(normalised, ownerId, cancellationToken);

        var items = await _dbContext.EntityAttachments
            .AsNoTracking()
            .Where(attachment => attachment.OwnerType == normalised && attachment.OwnerId == ownerId)
            .OrderByDescending(attachment => attachment.CreatedAtUtc)
            .Select(attachment => new AttachmentDto(
                attachment.Id,
                attachment.OwnerType,
                attachment.OwnerId,
                attachment.FileName,
                attachment.ContentType,
                attachment.FileSize,
                attachment.Description,
                attachment.UploadedByName,
                attachment.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new AttachmentListDto(items, CanUpload(normalised));
    }

    public async Task<AttachmentDto> UploadAsync(
        string ownerType,
        Guid ownerId,
        Stream content,
        string fileName,
        string contentType,
        long fileSize,
        string? description,
        CancellationToken cancellationToken = default)
    {
        var normalised = NormaliseOwner(ownerType);

        if (!CanUpload(normalised))
        {
            throw new AppException("You are not allowed to attach files to this document.", 403);
        }

        await EnsureOwnerExistsAsync(normalised, ownerId, cancellationToken);

        if (fileSize <= 0)
        {
            throw new AppException("Select a file to upload.", 400);
        }

        if (fileSize > MaxFileSizeBytes)
        {
            throw new AppException("Attachments must be 10 MB or smaller.", 400);
        }

        if (!AllowedContentTypes.Contains(contentType))
        {
            throw new AppException(
                "Unsupported attachment type. Use PDF, image, Word, Excel, text or CSV.",
                400);
        }

        var safeName = Path.GetFileName(fileName);
        var extension = Path.GetExtension(safeName);
        var key = $"attachments/{normalised.ToLowerInvariant()}/{ownerId:N}/{Guid.NewGuid():N}{extension}";

        using var buffer = new MemoryStream();
        await content.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();

        await _fileStorage.StoreAsync(key, new MemoryStream(bytes), contentType, cancellationToken);

        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(entity => entity.Id == _currentUser.UserId)
            .Select(entity => new { entity.FirstName, entity.LastName })
            .SingleOrDefaultAsync(cancellationToken);

        var entity = new EntityAttachment
        {
            OwnerType = normalised,
            OwnerId = ownerId,
            FileName = safeName,
            StorageKey = key,
            ContentType = contentType,
            FileSize = bytes.LongLength,
            Sha256Hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            Description = TrimToNull(description),
            UploadedByUserId = _currentUser.UserId ?? Guid.Empty,
            UploadedByName = user is null
                ? "Unknown user"
                : $"{user.FirstName} {user.LastName}".Trim()
        };

        _dbContext.EntityAttachments.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);

        return new AttachmentDto(
            entity.Id,
            entity.OwnerType,
            entity.OwnerId,
            entity.FileName,
            entity.ContentType,
            entity.FileSize,
            entity.Description,
            entity.UploadedByName,
            entity.CreatedAtUtc);
    }

    public async Task<AttachmentFile> DownloadAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.EntityAttachments
            .AsNoTracking()
            .SingleOrDefaultAsync(attachment => attachment.Id == id, cancellationToken)
            ?? throw new AppException("Attachment not found.", 404);

        await EnsureCanViewAsync(entity.OwnerType, entity.OwnerId, cancellationToken);

        var stream = await _fileStorage.OpenReadAsync(entity.StorageKey, cancellationToken)
            ?? throw new AppException("The stored attachment file is missing.", 404);

        return new AttachmentFile(stream, entity.ContentType, entity.FileName);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.EntityAttachments
            .SingleOrDefaultAsync(attachment => attachment.Id == id, cancellationToken)
            ?? throw new AppException("Attachment not found.", 404);

        var isAdmin = _currentUser.IsInRole(RoleNames.Admin);

        if (!isAdmin && entity.UploadedByUserId != _currentUser.UserId)
        {
            throw new AppException("Only the uploader or an administrator can remove this file.", 403);
        }

        _dbContext.EntityAttachments.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private bool CanUpload(string ownerType) =>
        _currentUser.IsInRole(RoleNames.Admin)
        || (ownerType == AttachmentOwnerTypes.PurchaseRequest
            && _currentUser.IsInRole(RoleNames.Requester))
        || (ownerType == AttachmentOwnerTypes.PurchaseRequest
            && _currentUser.IsInRole(RoleNames.DepartmentManager))
        || (ownerType == AttachmentOwnerTypes.GoodsReceipt
            && _currentUser.IsInRole(RoleNames.ProcurementOfficer));

    private async Task EnsureCanViewAsync(
        string ownerType,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (_currentUser.IsInRole(RoleNames.Admin)
            || _currentUser.IsInRole(RoleNames.ProcurementOfficer)
            || _currentUser.IsInRole(RoleNames.FinanceOfficer)
            || _currentUser.IsInRole(RoleNames.DepartmentManager))
        {
            return;
        }

        if (ownerType == AttachmentOwnerTypes.PurchaseRequest)
        {
            var ownerIdFromRequest = await _dbContext.PurchaseRequests
                .AsNoTracking()
                .Where(request => request.Id == ownerId)
                .Select(request => (Guid?)request.RequesterId)
                .SingleOrDefaultAsync(cancellationToken);

            if (ownerIdFromRequest == _currentUser.UserId)
            {
                return;
            }
        }

        throw new AppException("You are not allowed to view this document's attachments.", 403);
    }

    private async Task EnsureOwnerExistsAsync(
        string ownerType,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        var exists = ownerType switch
        {
            AttachmentOwnerTypes.PurchaseRequest => await _dbContext.PurchaseRequests
                .AnyAsync(request => request.Id == ownerId, cancellationToken),
            AttachmentOwnerTypes.GoodsReceipt => await _dbContext.GoodsReceipts
                .AnyAsync(receipt => receipt.Id == ownerId, cancellationToken),
            _ => false
        };

        if (!exists)
        {
            throw new AppException("The document this file belongs to was not found.", 404);
        }
    }

    private static string NormaliseOwner(string ownerType)
    {
        var normalised = (ownerType ?? string.Empty).Trim().ToUpperInvariant();

        if (normalised is not (AttachmentOwnerTypes.PurchaseRequest or AttachmentOwnerTypes.GoodsReceipt))
        {
            throw new AppException("Unsupported attachment owner type.", 400);
        }

        return normalised;
    }

    private static string? TrimToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
