using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;

namespace Agenda.Application.Panel;

/// <summary>Una cita como la ve el negocio: a diferencia del cliente, aquí sí aparecen los datos de contacto.</summary>
public sealed record PanelAppointmentDto(
    Guid Id,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Status,
    Guid ServiceId,
    string ServiceName,
    Guid EmployeeId,
    string EmployeeName,
    string CustomerName,
    string CustomerEmail,
    string CustomerPhone);

/// <summary>Un rango de horas del día, en la hora local del negocio.</summary>
public sealed record TimeRangeDto(TimeOnly Start, TimeOnly End);

/// <summary>
/// Un empleado en la agenda del día. <c>WorkingIntervals</c> es su horario de ese día sin los descansos; vacío si no
/// trabaja (día libre, día sin horario o empleado inactivo que solo aparece porque tenía citas).
/// </summary>
public sealed record PanelEmployeeDto(Guid Id, string Name, IReadOnlyList<TimeRangeDto> WorkingIntervals);

/// <param name="Now">La hora actual en la zona del negocio, para marcarla en la agenda.</param>
public sealed record PanelDayDto(
    DateOnly Date,
    DateTimeOffset Now,
    IReadOnlyList<PanelEmployeeDto> Employees,
    IReadOnlyList<PanelAppointmentDto> Appointments);

public sealed class PanelQueries(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmployeeRepository employees,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    /// <summary>
    /// La agenda de un día (hora local del negocio): los empleados con su horario de ese día y las citas en todos sus
    /// estados, ordenadas por hora.
    /// </summary>
    public async Task<PanelDayDto> GetDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var (dayStartUtc, dayEndUtc) = calendar.DayBoundsUtc(date);
        var dayAppointments = await appointments.GetBetweenAsync(dayStartUtc, dayEndUtc, cancellationToken);

        // Los empleados activos, y también los inactivos que tienen citas ese día: una cita vieja no puede quedar sin
        // columna. Los nombres se buscan una sola vez, no una vez por cita.
        var active = await employees.GetActiveAsync(cancellationToken);
        var missingIds = dayAppointments.Select(a => a.EmployeeId).Distinct()
            .Where(id => active.All(e => e.Id != id)).ToList();
        var dayEmployees = active.Concat(missingIds.Count > 0
            ? await employees.GetByIdsAsync(missingIds, cancellationToken)
            : []).ToList();
        var employeeNames = dayEmployees.ToDictionary(e => e.Id, e => e.Name);

        var serviceNames = (await services.GetByIdsAsync(dayAppointments.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);

        return new PanelDayDto(
            date,
            calendar.ToLocal(clock.GetUtcNow().UtcDateTime),
            dayEmployees.Select(e => ToDto(e, date)).ToList(),
            dayAppointments.Select(a => ToDto(a, serviceNames, employeeNames)).ToList());
    }

    private static PanelEmployeeDto ToDto(Employee employee, DateOnly date) =>
        new(employee.Id, employee.Name,
            employee.GetWorkingIntervals(date).Select(i => new TimeRangeDto(i.Start, i.End)).ToList());

    private PanelAppointmentDto ToDto(
        Appointment a, Dictionary<Guid, string> serviceNames, Dictionary<Guid, string> employeeNames) =>
        new(a.Id,
            calendar.ToLocal(a.StartUtc),
            calendar.ToLocal(a.EndUtc),
            a.Status.ToString(),
            a.ServiceId,
            serviceNames[a.ServiceId],
            a.EmployeeId,
            employeeNames[a.EmployeeId],
            a.Customer.Name,
            a.Customer.Email,
            a.Customer.Phone);
}
