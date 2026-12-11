using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Audit;
using ProcureMind.Application.Common;
using ProcureMind.Application.Procurement;
using ProcureMind.Domain.Common;
using ProcureMind.Domain.Procurement;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Procurement;

public class VendorService : IVendorService
{
    private readonly ProcureMindDbContext _dbContext;
    private readonly ICurrentUser _currentUser;
    private readonly IAuditService _auditService;

    public VendorService(
        ProcureMindDbContext dbContext,
        ICurrentUser currentUser,
        IAuditService auditService)
    {
        _dbContext = dbContext;
        _currentUser = currentUser;
        _auditService = auditService;
    }

    public async Task<PagedResult<VendorSummaryDto>> GetPagedAsync(
        VendorListQuery query,
        CancellationToken cancellationToken = default)
    {
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        IQueryable<Vendor> vendors = _dbContext.Vendors.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = ParseStatus(query.Status);
            vendors = vendors.Where(vendor => vendor.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            vendors = vendors.Where(vendor => vendor.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            vendors = vendors.Where(vendor =>
                vendor.VendorCode.Contains(search)
                || vendor.LegalName.Contains(search)
                || vendor.ContactPerson.Contains(search)
                || vendor.Email.Contains(search));
        }

        vendors = query.SortBy?.Trim().ToLowerInvariant() switch
        {
            "vendornumber" or "vendorcode" => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.VendorCode)
                : vendors.OrderBy(vendor => vendor.VendorCode),
            "legalname" => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.LegalName)
                : vendors.OrderBy(vendor => vendor.LegalName),
            "status" => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.Status)
                : vendors.OrderBy(vendor => vendor.Status),
            "category" => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.Category)
                : vendors.OrderBy(vendor => vendor.Category),
            "updatedat" => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.UpdatedAtUtc)
                : vendors.OrderBy(vendor => vendor.UpdatedAtUtc),
            _ => query.SortDescending
                ? vendors.OrderByDescending(vendor => vendor.CreatedAtUtc)
                : vendors.OrderBy(vendor => vendor.CreatedAtUtc)
        };

        var totalCount = await vendors.CountAsync(cancellationToken);
        var items = await vendors
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(vendor => new VendorSummaryDto(
                vendor.Id,
                vendor.VendorCode,
                vendor.LegalName,
                vendor.ContactPerson,
                vendor.Email,
                vendor.Category,
                vendor.Country,
                vendor.Status,
                vendor.CreatedAtUtc,
                vendor.UpdatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<VendorSummaryDto>(items, page, pageSize, totalCount);
    }

    public async Task<VendorDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var vendor = await _dbContext.Vendors
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Vendor not found.", 404);

        return Map(vendor);
    }

    public async Task<VendorDto> CreateAsync(
        CreateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var vendorCode = string.IsNullOrWhiteSpace(request.VendorCode)
            ? await NextVendorCodeAsync(cancellationToken)
            : NormalizeCode(request.VendorCode);

        await EnsureCodeAvailableAsync(vendorCode, null, cancellationToken);

        var entity = new Vendor
        {
            VendorCode = vendorCode,
            LegalName = request.LegalName.Trim(),
            ContactPerson = request.ContactPerson.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            Phone = TrimToNull(request.Phone),
            Address = TrimToNull(request.Address),
            Country = request.Country.Trim(),
            TaxIdentifier = TrimToNull(request.TaxIdentifier),
            PaymentTerms = TrimToNull(request.PaymentTerms),
            Category = TrimToNull(request.Category),
            Status = request.Status,
            Notes = TrimToNull(request.Notes),
            CreatedByUserId = userId
        };

        _dbContext.Vendors.Add(entity);
        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Vendor.Created",
            nameof(Vendor),
            entity.Id,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.VendorCode,
                entity.LegalName,
                entity.Email,
                entity.Country,
                entity.Category,
                entity.Status
            })), cancellationToken);

        return Map(entity);
    }

    public async Task<VendorDto> UpdateAsync(
        Guid id,
        UpdateVendorRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var entity = await _dbContext.Vendors
            .SingleOrDefaultAsync(vendor => vendor.Id == id, cancellationToken)
            ?? throw new AppException("Vendor not found.", 404);

        var vendorCode = string.IsNullOrWhiteSpace(request.VendorCode)
            ? entity.VendorCode
            : NormalizeCode(request.VendorCode);

        if (!string.Equals(vendorCode, entity.VendorCode, StringComparison.OrdinalIgnoreCase))
        {
            await EnsureCodeAvailableAsync(vendorCode, entity.Id, cancellationToken);
        }

        var before = JsonSerializer.Serialize(new
        {
            entity.VendorCode,
            entity.LegalName,
            entity.ContactPerson,
            entity.Email,
            entity.Phone,
            entity.Address,
            entity.Country,
            entity.TaxIdentifier,
            entity.PaymentTerms,
            entity.Category,
            entity.Notes
        });

        entity.VendorCode = vendorCode;
        entity.LegalName = request.LegalName.Trim();
        entity.ContactPerson = request.ContactPerson.Trim();
        entity.Email = request.Email.Trim().ToLowerInvariant();
        entity.Phone = TrimToNull(request.Phone);
        entity.Address = TrimToNull(request.Address);
        entity.Country = request.Country.Trim();
        entity.TaxIdentifier = TrimToNull(request.TaxIdentifier);
        entity.PaymentTerms = TrimToNull(request.PaymentTerms);
        entity.Category = TrimToNull(request.Category);
        entity.Notes = TrimToNull(request.Notes);
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Vendor.Updated",
            nameof(Vendor),
            entity.Id,
            BeforeJson: before,
            AfterJson: JsonSerializer.Serialize(new
            {
                entity.VendorCode,
                entity.LegalName,
                entity.ContactPerson,
                entity.Email,
                entity.Phone,
                entity.Address,
                entity.Country,
                entity.TaxIdentifier,
                entity.PaymentTerms,
                entity.Category,
                entity.Notes
            })), cancellationToken);

        return Map(entity);
    }

    public async Task<VendorDto> ChangeStatusAsync(
        Guid id,
        ChangeVendorStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();

        var entity = await _dbContext.Vendors
            .SingleOrDefaultAsync(vendor => vendor.Id == id, cancellationToken)
            ?? throw new AppException("Vendor not found.", 404);

        if (entity.Status == request.Status)
        {
            return Map(entity);
        }

        var previousStatus = entity.Status;
        var reason = TrimToNull(request.Reason);

        entity.Status = request.Status;
        entity.UpdatedAtUtc = DateTime.UtcNow;

        await SaveAsync(cancellationToken);

        await _auditService.RecordAsync(new AuditRecord(
            userId,
            "Vendor.StatusChanged",
            nameof(Vendor),
            entity.Id,
            BeforeJson: JsonSerializer.Serialize(new { Status = previousStatus }),
            AfterJson: JsonSerializer.Serialize(new { Status = request.Status }),
            Reason: reason), cancellationToken);

        return Map(entity);
    }

    private Guid RequireUserId() =>
        _currentUser.UserId ?? throw new AppException("Authenticated user id was not found in the token.", 401);

    private async Task<string> NextVendorCodeAsync(CancellationToken cancellationToken)
    {
        var prefix = VendorNumbering.BuildPrefix(DateTime.UtcNow.Year);

        var codes = await _dbContext.Vendors
            .AsNoTracking()
            .Where(vendor => vendor.VendorCode.StartsWith(prefix))
            .Select(vendor => vendor.VendorCode)
            .ToListAsync(cancellationToken);

        return VendorNumbering.NextCode(codes, DateTime.UtcNow.Year);
    }

    private async Task EnsureCodeAvailableAsync(
        string vendorCode,
        Guid? excludeId,
        CancellationToken cancellationToken)
    {
        var exists = await _dbContext.Vendors
            .AnyAsync(vendor => vendor.VendorCode == vendorCode
                && (excludeId == null || vendor.Id != excludeId), cancellationToken);

        if (exists)
        {
            throw new AppException($"Vendor code '{vendorCode}' is already in use.", 409);
        }
    }

    private static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    private static VendorStatus ParseStatus(string status)
    {
        try
        {
            return EnumWire.FromWire<VendorStatus>(status);
        }
        catch (ArgumentException)
        {
            throw new AppException($"Unknown vendor status '{status}'.");
        }
    }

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
                "The vendor was modified by another user. Reload it and try again.", 409);
        }
        catch (DbUpdateException exception) when (IsUniqueViolation(exception))
        {
            throw new AppException(
                "A vendor with that code already exists. Reload the list and try again.", 409);
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException sql && sql.Number is 2601 or 2627;

    private static VendorDto Map(Vendor vendor) =>
        new(
            vendor.Id,
            vendor.VendorCode,
            vendor.LegalName,
            vendor.ContactPerson,
            vendor.Email,
            vendor.Phone,
            vendor.Address,
            vendor.Country,
            vendor.TaxIdentifier,
            vendor.PaymentTerms,
            vendor.Category,
            vendor.Status,
            vendor.Notes,
            vendor.CreatedAtUtc,
            vendor.UpdatedAtUtc);
}
