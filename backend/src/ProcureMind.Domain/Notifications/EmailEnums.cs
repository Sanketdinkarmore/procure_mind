namespace ProcureMind.Domain.Notifications;

public enum EmailMode
{
    Demo,
    Real
}

public enum EmailStatus
{
    Queued,
    Simulated,
    Sent,
    Failed
}
