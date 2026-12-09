using System.Collections.Concurrent;
using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Email;

namespace Agenda.IntegrationTests.Api;

/// <summary>En vez de enviar, guarda los correos. Se puede hacer fallar para probar los reintentos.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Sent { get; } = new();

    public bool Fail { get; set; }

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (Fail)
            throw new InvalidOperationException("El servidor de correo no responde.");

        Sent.Enqueue(message);
        return Task.CompletedTask;
    }
}
