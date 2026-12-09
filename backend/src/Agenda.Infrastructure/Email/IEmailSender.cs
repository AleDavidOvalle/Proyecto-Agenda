using Agenda.Application.Abstractions;

namespace Agenda.Infrastructure.Email;

/// <summary>Envía un correo de verdad. Las pruebas lo cambian por uno falso.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
