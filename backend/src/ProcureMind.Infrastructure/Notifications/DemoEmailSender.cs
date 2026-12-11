using ProcureMind.Application.Notifications;

namespace ProcureMind.Infrastructure.Notifications;

/// <summary>
/// Default transport: records that a message would have been sent, without contacting
/// any provider. The caller stores the outbox row as SIMULATED, never as delivered.
/// </summary>
public class DemoEmailSender : IEmailSender
{
    public Task<EmailSendResult> SendAsync(
        EmailEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Demo mode never claims delivery; attachments are accepted and dropped, exactly
        // as a simulated transport should. The caller already recorded what it sent.
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new EmailSendResult(
            Delivered: false,
            ProviderMessageId: $"demo-{Guid.NewGuid():N}",
            Error: null));
    }
}
