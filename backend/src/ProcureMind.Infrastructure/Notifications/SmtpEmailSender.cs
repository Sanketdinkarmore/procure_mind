using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using ProcureMind.Application.Notifications;

namespace ProcureMind.Infrastructure.Notifications;

/// <summary>
/// SMTP transport used only when <c>Email:Mode</c> is <c>Real</c> and credentials are
/// configured. Failures are returned, never swallowed, so the outbox row is marked FAILED.
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _options;

    public SmtpEmailSender(IOptions<EmailOptions> options)
    {
        _options = options.Value;
    }

    public async Task<EmailSendResult> SendAsync(
        EmailEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        if (!_options.HasCredentials)
        {
            return new EmailSendResult(
                Delivered: false,
                ProviderMessageId: null,
                Error: "Real email mode is enabled but SMTP host/credentials are not configured.");
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromAddress, _options.FromName),
                Subject = envelope.Subject,
                Body = envelope.Body,
                IsBodyHtml = false
            };

            message.To.Add(string.IsNullOrWhiteSpace(envelope.ToName)
                ? new MailAddress(envelope.ToAddress)
                : new MailAddress(envelope.ToAddress, envelope.ToName));

            foreach (var attachment in envelope.Attachments ?? [])
            {
                message.Attachments.Add(new Attachment(
                    new MemoryStream(attachment.Content),
                    attachment.FileName,
                    attachment.ContentType));
            }

            using var client = new SmtpClient(_options.Host, _options.Port)
            {
                EnableSsl = _options.UseStartTls,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(_options.Username, _options.Password)
            };

            await client.SendMailAsync(message, cancellationToken);

            return new EmailSendResult(
                Delivered: true,
                ProviderMessageId: $"smtp-{Guid.NewGuid():N}",
                Error: null);
        }
        catch (Exception exception) when (exception is SmtpException or InvalidOperationException)
        {
            return new EmailSendResult(
                Delivered: false,
                ProviderMessageId: null,
                Error: exception.Message);
        }
    }
}
