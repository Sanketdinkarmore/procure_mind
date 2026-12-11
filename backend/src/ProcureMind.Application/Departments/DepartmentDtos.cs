namespace ProcureMind.Application.Departments;

public record CreateDepartmentRequest(string Name, string Code, Guid? ManagerUserId);

public record UpdateDepartmentRequest(string Name, string Code, Guid? ManagerUserId, bool IsActive);

public record DepartmentDto(
    Guid Id,
    string Name,
    string Code,
    Guid? ManagerUserId,
    bool IsActive,
    DateTime CreatedAtUtc);
