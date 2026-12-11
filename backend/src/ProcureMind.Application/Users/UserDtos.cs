namespace ProcureMind.Application.Users;

public record CreateUserRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    Guid? DepartmentId,
    IReadOnlyList<string> Roles);

public record UpdateUserRequest(
    string FirstName,
    string LastName,
    Guid? DepartmentId);

public record UpdateUserStatusRequest(bool IsActive);

public record UpdateUserRolesRequest(IReadOnlyList<string> Roles);

public record UserDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    Guid? DepartmentId,
    bool IsActive,
    DateTime CreatedAtUtc,
    IReadOnlyList<string> Roles);
