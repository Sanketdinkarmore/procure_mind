namespace ProcureMind.Domain.Identity;

public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Requester = "Requester";
    public const string DepartmentManager = "DepartmentManager";
    public const string ProcurementOfficer = "ProcurementOfficer";
    public const string FinanceOfficer = "FinanceOfficer";

    public static readonly IReadOnlyList<string> All =
    [
        Admin,
        Requester,
        DepartmentManager,
        ProcurementOfficer,
        FinanceOfficer
    ];

    /// <summary>Roles that can act on an approval step, and so may be delegated to.</summary>
    public static readonly IReadOnlyList<string> Approvers =
    [
        Admin,
        DepartmentManager,
        ProcurementOfficer,
        FinanceOfficer
    ];
}
