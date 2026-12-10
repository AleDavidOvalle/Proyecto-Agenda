using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;

namespace Agenda.Application.Configuration;

/// <summary>
/// Las citas confirmadas que un empleado tiene por delante, para revisar que un cambio de configuración no deje
/// ninguna por fuera (D-21) y, si las deja, describirlas en el 409.
/// </summary>
public sealed class PendingAppointments(
    IAppointmentRepository appointments,
    IServiceRepository services,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    public Task<IReadOnlyList<Appointment>> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
        appointments.GetConfirmedForEmployeeFromAsync(employeeId, clock.GetUtcNow().UtcDateTime, cancellationToken);

    /// <summary>Si la cita cabe en el horario actual del empleado (en la hora local del negocio).</summary>
    public bool Fits(Employee employee, Appointment appointment)
    {
        var start = calendar.ToLocal(appointment.StartUtc);
        var end = calendar.ToLocal(appointment.EndUtc);
        return start.Date == end.Date
            && employee.WorksDuring(DateOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(start.DateTime), TimeOnly.FromDateTime(end.DateTime));
    }

    /// <summary>"1 cita confirmada" o "3 citas confirmadas".</summary>
    public static string Count(int count) => count == 1 ? "1 cita confirmada" : $"{count} citas confirmadas";

    public async Task<IReadOnlyList<AppointmentInTheWayDto>> DescribeAsync(
        IReadOnlyList<Appointment> pending, CancellationToken cancellationToken)
    {
        var names = (await services.GetByIdsAsync(pending.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);
        return pending
            .Select(a => new AppointmentInTheWayDto(
                a.Id, calendar.ToLocal(a.StartUtc), calendar.ToLocal(a.EndUtc), names[a.ServiceId], a.Customer.Name))
            .ToList();
    }
}
