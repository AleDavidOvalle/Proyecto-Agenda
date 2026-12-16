using Agenda.Application.Common;

namespace Agenda.Infrastructure.Email;

/// <summary>
/// Un correo en la bandeja de salida (D-14). Nada se borra (regla 6): al enviarse queda con <see cref="SentUtc"/>, y
/// así queda el historial de qué se le envió a cada cliente.
/// </summary>
public sealed class OutboxEmail
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public string To { get; private init; } = string.Empty;

    public string Subject { get; private init; } = string.Empty;

    /// <summary>El texto completo mientras está pendiente; después de enviado, sin los códigos de los links.</summary>
    public string Body { get; private set; } = string.Empty;

    public DateTime CreatedUtc { get; private init; }

    /// <summary>Cuándo se puede intentar enviar: al principio, ya; después de un fallo, más tarde.</summary>
    public DateTime NextAttemptUtc { get; private set; }

    public int Attempts { get; private set; }

    public DateTime? SentUtc { get; private set; }

    public string? LastError { get; private set; }

    private OutboxEmail() { } // Para EF Core.

    public static OutboxEmail Create(string to, string subject, string body, DateTime nowUtc) => new()
    {
        To = to,
        Subject = subject,
        Body = body,
        CreatedUtc = nowUtc,
        NextAttemptUtc = nowUtc,
    };

    public void MarkSent(DateTime nowUtc)
    {
        Attempts++;
        SentUtc = nowUtc;
        Body = PublicLinks.HideCodes(Body);
        LastError = null;
    }

    /// <summary>Espera cada vez más entre intentos: 1, 2, 4, 8 minutos.</summary>
    public void MarkFailed(string error, DateTime nowUtc)
    {
        Attempts++;
        LastError = error.Length > 1000 ? error[..1000] : error;
        NextAttemptUtc = nowUtc + TimeSpan.FromMinutes(Math.Pow(2, Attempts - 1));
    }
}
