using Agenda.Application.Abstractions;
using Agenda.Infrastructure.Persistence;

namespace Agenda.Infrastructure.Email;

/// <summary>
/// Agrega el correo al mismo DbContext que usan los repositorios: se guarda en el mismo SaveChanges, y por lo tanto
/// en la misma transacción, que la cita.
/// </summary>
internal sealed class EmailOutbox(AgendaDbContext db, TimeProvider clock) : IEmailOutbox
{
    public void Enqueue(EmailMessage message) =>
        db.OutboxEmails.Add(OutboxEmail.Create(message.To, message.Subject, message.Body, clock.GetUtcNow().UtcDateTime));
}
