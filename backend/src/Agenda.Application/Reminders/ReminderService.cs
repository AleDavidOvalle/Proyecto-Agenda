using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Application.Emails;

namespace Agenda.Application.Reminders;

/// <summary>
/// Pone en la bandeja de salida los recordatorios que ya tocan (24 horas antes de la cita, D-16). Lo llama un
/// proceso en segundo plano cada pocos minutos.
/// </summary>
public sealed class ReminderService(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmployeeRepository employees,
    IEmailOutbox outbox,
    AppointmentEmails emails,
    TimeProvider clock)
{
    private const int BatchSize = 50;

    /// <summary>Devuelve cuántos recordatorios encoló.</summary>
    public async Task<int> QueueDueRemindersAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var due = await appointments.GetDueForReminderAsync(now, BatchSize, cancellationToken);
        if (due.Count == 0)
            return 0;

        var serviceNames = (await services.GetByIdsAsync(due.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);
        var employeeNames = (await employees.GetByIdsAsync(due.Select(a => a.EmployeeId).Distinct().ToList(), cancellationToken))
            .ToDictionary(e => e.Id, e => e.Name);

        var queued = 0;
        foreach (var appointment in due)
        {
            // El recordatorio trae su propio link para cancelar; el de la confirmación sigue sirviendo (D-16).
            var code = appointment.IssueCancellationCode(now);
            appointment.MarkReminderQueued(now);
            outbox.Enqueue(emails.Reminder(
                appointment, serviceNames[appointment.ServiceId], employeeNames[appointment.EmployeeId], code));

            // Una transacción por cita: la marca y el correo se guardan juntos, así que el recordatorio no se manda
            // dos veces ni se pierde, aunque el proceso se caiga a mitad del lote.
            try
            {
                await appointments.SaveChangesAsync(cancellationToken);
            }
            catch (ConcurrencyConflictException)
            {
                // La cita cambió después de leerla; por ejemplo, el cliente la canceló en ese mismo instante (D-23). No
                // se guarda nada de ella, y la vuelta termina aquí: los cambios que no se guardaron siguen pendientes
                // en este DbContext. La siguiente vuelta, con uno nuevo, la vuelve a leer; si quedó cancelada, ya no le
                // toca recordatorio.
                return queued;
            }

            queued++;
        }

        return queued;
    }
}
