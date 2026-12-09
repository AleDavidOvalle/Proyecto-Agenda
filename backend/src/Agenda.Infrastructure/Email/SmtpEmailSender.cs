using Agenda.Application.Abstractions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Agenda.Infrastructure.Email;

/// <summary>
/// Envía por SMTP con MailKit (Microsoft desaconseja System.Net.Mail.SmtpClient para proyectos nuevos). En desarrollo
/// el servidor SMTP es Mailpit, que atrapa los correos y no los entrega a nadie.
/// </summary>
internal sealed class SmtpEmailSender(EmailOptions options) : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var mime = new MimeMessage();
        mime.From.Add(MailboxAddress.Parse(options.From));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;
        mime.Body = new TextPart("plain") { Text = message.Body };

        using var smtp = new SmtpClient();
        // Mailpit no usa TLS. Con un servidor real, Auto usa STARTTLS si el servidor lo ofrece.
        await smtp.ConnectAsync(options.SmtpHost, options.SmtpPort, SecureSocketOptions.Auto, cancellationToken);
        await smtp.SendAsync(new SendRequest(mime), cancellationToken);
        await smtp.DisconnectAsync(quit: true, cancellationToken);
    }
}
