using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Email;

/// <summary>Envía los correos pendientes de la bandeja de salida (D-14). Un correo que falla se reintenta más tarde.</summary>
public sealed class OutboxProcessor(
    AgendaDbContext db,
    IEmailSender sender,
    EmailOptions options,
    TimeProvider clock,
    ILogger<OutboxProcessor> logger)
{
    private const int BatchSize = 20;

    /// <summary>Envía un lote de pendientes y devuelve cuántos se enviaron.</summary>
    public async Task<int> ProcessPendingAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var pending = await db.OutboxEmails
            .Where(e => e.SentUtc == null && e.Attempts < options.MaxAttempts && e.NextAttemptUtc <= now)
            .OrderBy(e => e.CreatedUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var email in pending)
        {
            try
            {
                await sender.SendAsync(new EmailMessage(email.To, email.Subject, email.Body), cancellationToken);
                email.MarkSent(clock.GetUtcNow().UtcDateTime);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                email.MarkFailed(ex.Message, clock.GetUtcNow().UtcDateTime);
                logger.LogWarning(ex, "No se pudo enviar el correo {EmailId} (intento {Attempt}).", email.Id, email.Attempts);
            }

            // Se guarda después de cada correo: si el proceso se cae a mitad del lote, no se reenvían los ya enviados.
            await db.SaveChangesAsync(cancellationToken);
        }

        return sent;
    }
}
