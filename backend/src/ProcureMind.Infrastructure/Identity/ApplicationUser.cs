using Microsoft.AspNetCore.Identity;

namespace ProcureMind.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public Guid? DepartmentId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }

    // Per-event email preferences. In-app notifications are always written; these only
    // control the outbox copy a user receives.
    public bool NotifyApprovalEmails { get; set; } = true;

    public bool NotifyOverdueEmails { get; set; } = true;

    public bool NotifyDailyDigest { get; set; } = true;
}
