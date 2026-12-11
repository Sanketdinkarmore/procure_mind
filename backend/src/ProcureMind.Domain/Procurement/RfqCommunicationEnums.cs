namespace ProcureMind.Domain.Procurement;

public enum RfqCommunicationMode
{
    Demo,
    Email
}

public enum RfqCommunicationStatus
{
    Queued,
    Simulated,
    Sent,
    Failed
}
