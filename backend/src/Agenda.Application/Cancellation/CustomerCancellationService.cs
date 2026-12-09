using Agenda.Application.Abstractions;
using Agenda.Application.Booking;
using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Appointments;

namespace Agenda.Application.Cancellation;

/// <summary>
/// El cliente cancela con el link de su correo (regla 5, D-15). Si la cita no existe o el código no coincide, la
/// respuesta es la misma (404): el link no revela si una cita existe.
/// </summary>
public sealed class CustomerCancellationService(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmployeeRepository employees,
    IEmailOutbox outbox,
    IAgendaNotifier notifier,
    AppointmentEmails emails,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    /// <summary>Los datos de la cita, para que el cliente vea qué va a cancelar antes de confirmar.</summary>
    public async Task<AppointmentDto> GetAsync(Guid appointmentId, string code, CancellationToken cancellationToken)
    {
        var appointment = await FindAsync(appointmentId, code, cancellationToken);
        return await ToDtoAsync(appointment, cancellationToken);
    }

    public async Task<AppointmentDto> CancelAsync(Guid appointmentId, string code, CancellationToken cancellationToken)
    {
        var appointment = await FindAsync(appointmentId, code, cancellationToken);

        // La regla de las 2 horas y los bloques que se liberan (D-07) están en la entidad.
        appointment.CancelByCustomer(clock.GetUtcNow().UtcDateTime);

        var dto = await ToDtoAsync(appointment, cancellationToken);
        outbox.Enqueue(emails.Cancellation(appointment, dto.ServiceName));
        await appointments.SaveChangesAsync(cancellationToken);

        await notifier.AgendaChangedAsync(calendar.LocalDateOf(appointment.StartUtc), cancellationToken);
        return dto;
    }

    private async Task<Appointment> FindAsync(Guid appointmentId, string code, CancellationToken cancellationToken)
    {
        var appointment = await appointments.GetAsync(appointmentId, cancellationToken);
        if (appointment is null || !appointment.MatchesCancellationCode(code))
            throw new NotFoundException("El link para cancelar no es válido.");
        return appointment;
    }

    private async Task<AppointmentDto> ToDtoAsync(Appointment appointment, CancellationToken cancellationToken)
    {
        var service = await services.GetAsync(appointment.ServiceId, cancellationToken);
        var employee = await employees.GetAsync(appointment.EmployeeId, cancellationToken);
        return new AppointmentDto(
            appointment.Id, service!.Name, appointment.EmployeeId, employee!.Name,
            calendar.ToLocal(appointment.StartUtc), calendar.ToLocal(appointment.EndUtc), appointment.Status.ToString());
    }
}
