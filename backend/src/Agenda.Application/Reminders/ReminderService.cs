using Agenda.Application.Abstractions;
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

        foreach (var appointment in due)
        {
            // El recordatorio trae su propio link para cancelar; el de la confirmación sigue sirviendo (D-16).
            var code = appointment.IssueCancellationCode(now);
            appointment.MarkReminderQueued(now);
            outbox.Enqueue(emails.Reminder(
                appointment, serviceNames[appointment.ServiceId], employeeNames[appointment.EmployeeId], code));

            // Una transacción por cita: la marca y el correo se guardan juntos, así que el recordatorio no se manda
            // dos veces ni se pierde, aunque el proceso se caiga a mitad del lote.
            await appointments.SaveChangesAsync(cancellationToken);
        }

        return due.Count;
    }
}
