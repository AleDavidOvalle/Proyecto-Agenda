using Agenda.Application.Abstractions;
using Agenda.Application.Availability;
using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Appointments;

namespace Agenda.Application.Booking;

/// <param name="EmployeeId">El empleado elegido, o null para "cualquiera".</param>
/// <param name="Start">La hora del turno, con su zona horaria (ej. 2026-12-07T10:00:00-05:00).</param>
public sealed record BookAppointmentCommand(
    Guid ServiceId,
    Guid? EmployeeId,
    DateTimeOffset Start,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone);

public sealed record AppointmentDto(
    Guid Id,
    string ServiceName,
    Guid EmployeeId,
    string EmployeeName,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Status);

public sealed class BookingService(
    IServiceRepository services,
    IAppointmentRepository appointments,
    AvailabilityQueries availability,
    IAgendaNotifier notifier,
    IEmailOutbox outbox,
    AppointmentEmails emails,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    public async Task<AppointmentDto> BookAsync(BookAppointmentCommand command, CancellationToken cancellationToken)
    {
        var customer = new Customer(command.CustomerName, command.CustomerEmail, command.CustomerPhone);
        var service = await services.GetAsync(command.ServiceId, cancellationToken)
            ?? throw new NotFoundException("El servicio no existe.");

        // Antes de buscar turnos: un servicio inactivo no tiene turnos libres, y sin esta revisión el cliente recibiría
        // "ese turno ya no está libre" (409) en vez del motivo real.
        service.EnsureBookable();

        var startUtc = command.Start.UtcDateTime;
        var date = calendar.LocalDateOf(startUtc);

        // El turno tiene que estar entre los libres: dentro del horario, fuera de descansos y sin otra cita.
        foreach (var employee in await availability.GetCandidatesAsync(service, command.EmployeeId, cancellationToken))
        {
            var freeStarts = await availability.GetAvailableStartsAsync(employee, service, date, cancellationToken);
            if (!freeStarts.Contains(startUtc))
                continue;

            var now = clock.GetUtcNow().UtcDateTime;
            var appointment = Appointment.Book(employee, service, startUtc, customer, now);
            appointments.Add(appointment);

            // El correo de confirmación con el link para cancelar se guarda junto con la cita (D-14, D-15).
            var cancellationCode = appointment.IssueCancellationCode(now);
            outbox.Enqueue(emails.Confirmation(appointment, service.Name, employee.Name, cancellationCode));

            // Si otra persona reservó el mismo turno entre la consulta y este guardado, la base de datos
            // la rechaza aquí (D-03) y el cliente recibe SlotUnavailableException.
            await appointments.SaveChangesAsync(cancellationToken);

            // Ya está guardada: ahora se avisa al panel para que la agenda de ese día se actualice sola (D-13).
            await notifier.AgendaChangedAsync(date, cancellationToken);

            return new AppointmentDto(
                appointment.Id, service.Name, employee.Id, employee.Name,
                calendar.ToLocal(appointment.StartUtc), calendar.ToLocal(appointment.EndUtc),
                appointment.Status.ToString());
        }

        throw new SlotUnavailableException();
    }
}
