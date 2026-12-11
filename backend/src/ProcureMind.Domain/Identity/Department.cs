using ProcureMind.Domain.Common;

namespace ProcureMind.Domain.Identity;

public class Department : EntityBase
{
    public string Name { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public Guid? ManagerUserId { get; set; }

    public bool IsActive { get; set; } = true;
}
