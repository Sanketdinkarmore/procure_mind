using Microsoft.EntityFrameworkCore;
using ProcureMind.Application.Common;
using ProcureMind.Application.Departments;
using ProcureMind.Domain.Identity;
using ProcureMind.Infrastructure.Persistence;

namespace ProcureMind.Infrastructure.Identity;

public class DepartmentService : IDepartmentService
{
    private readonly ProcureMindDbContext _dbContext;

    public DepartmentService(ProcureMindDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DepartmentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Departments
            .OrderBy(x => x.Name)
            .Select(x => new DepartmentDto(
                x.Id,
                x.Name,
                x.Code,
                x.ManagerUserId,
                x.IsActive,
                x.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<DepartmentDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var department = await _dbContext.Departments
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Department not found.", 404);

        return Map(department);
    }

    public async Task<DepartmentDto> CreateAsync(
        CreateDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        var exists = await _dbContext.Departments.AnyAsync(x => x.Code == code, cancellationToken);
        if (exists)
        {
            throw new AppException("Department code already exists.");
        }

        var department = new Department
        {
            Name = request.Name.Trim(),
            Code = code,
            ManagerUserId = request.ManagerUserId,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Departments.Add(department);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return Map(department);
    }

    public async Task<DepartmentDto> UpdateAsync(
        Guid id,
        UpdateDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var department = await _dbContext.Departments
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new AppException("Department not found.", 404);

        var code = request.Code.Trim().ToUpperInvariant();
        var duplicate = await _dbContext.Departments
            .AnyAsync(x => x.Code == code && x.Id != id, cancellationToken);

        if (duplicate)
        {
            throw new AppException("Department code already exists.");
        }

        department.Name = request.Name.Trim();
        department.Code = code;
        department.ManagerUserId = request.ManagerUserId;
        department.IsActive = request.IsActive;
        department.UpdatedAtUtc = DateTime.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Map(department);
    }

    private static DepartmentDto Map(Department department) =>
        new(
            department.Id,
            department.Name,
            department.Code,
            department.ManagerUserId,
            department.IsActive,
            department.CreatedAtUtc);
}
