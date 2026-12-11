using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Appointments;

namespace Agenda.Application.Panel;

/// <summary>
/// El negocio cambia el estado de una cita desde el panel (D-20). Cada acción llama a su método de la entidad, que es
/// donde están las reglas: solo se cambia una cita confirmada, y atendida o no asistió solo desde la hora de inicio.
/// <c>staffUserId</c> es el usuario del panel que hace el cambio: queda en el historial de la cita (D-24).
/// </summary>
public sealed class PanelAppointmentActions(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmailOutbox outbox,
    IAgendaNotifier notifier,
    AppointmentEmails emails,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    public async Task MarkAttendedAsync(Guid appointmentId, Guid staffUserId, CancellationToken cancellationToken)
    {
        var appointment = await FindAsync(appointmentId, cancellationToken);
        appointment.MarkAttended(staffUserId, clock.GetUtcNow().UtcDateTime);
        await SaveAndNotifyAsync(appointment, cancellationToken);
    }

    public async Task MarkNoShowAsync(Guid appointmentId, Guid staffUserId, CancellationToken cancellationToken)
    {
        var appointment = await FindAsync(appointmentId, cancellationToken);
        appointment.MarkNoShow(staffUserId, clock.GetUtcNow().UtcDateTime);
        await SaveAndNotifyAsync(appointment, cancellationToken);
    }

    /// <summary>
    /// El negocio puede cancelar en cualquier momento; el turno vuelve a quedar libre y al cliente le llega un correo,
    /// que se guarda en la bandeja de salida en la misma transacción (D-14).
    /// </summary>
    public async Task CancelAsync(Guid appointmentId, Guid staffUserId, CancellationToken cancellationToken)
    {
        var appointment = await FindAsync(appointmentId, cancellationToken);
        appointment.CancelByBusiness(staffUserId, clock.GetUtcNow().UtcDateTime);

        var service = await services.GetAsync(appointment.ServiceId, cancellationToken);
        outbox.Enqueue(emails.CancellationByBusiness(appointment, service!.Name));
        await SaveAndNotifyAsync(appointment, cancellationToken);
    }

    private async Task<Appointment> FindAsync(Guid appointmentId, CancellationToken cancellationToken) =>
        await appointments.GetAsync(appointmentId, cancellationToken)
        ?? throw new NotFoundException("No encontramos la cita.");

    // Los demás paneles abiertos en ese día se actualizan solos (D-13).
    private async Task SaveAndNotifyAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        await appointments.SaveChangesAsync(cancellationToken);
        await notifier.AgendaChangedAsync(calendar.LocalDateOf(appointment.StartUtc), cancellationToken);
    }
}
