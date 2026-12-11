using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;

namespace Agenda.Application.Panel;

/// <summary>
/// Un cambio de estado de la cita (D-24). <c>StaffUserName</c> es quien lo hizo desde el panel; null si fue el cliente.
/// </summary>
public sealed record PanelStatusChangeDto(DateTimeOffset At, string Status, string? StaffUserName);

/// <summary>
/// Una cita como la ve el negocio: a diferencia del cliente, aquí sí aparecen los datos de contacto y el historial de
/// sus estados, del más viejo al más nuevo.
/// </summary>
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
    string CustomerPhone,
    IReadOnlyList<PanelStatusChangeDto> History);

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

/// <summary>El horario de un empleado en un día de la semana; vacío si ese día no trabaja.</summary>
public sealed record PanelEmployeeDayDto(DateOnly Date, IReadOnlyList<TimeRangeDto> WorkingIntervals);

/// <summary>Un empleado en la agenda de la semana, con su horario de cada día, de lunes a domingo.</summary>
public sealed record PanelWeekEmployeeDto(Guid Id, string Name, IReadOnlyList<PanelEmployeeDayDto> Days);

/// <param name="Start">El lunes de la semana.</param>
/// <param name="End">El domingo de la semana.</param>
/// <param name="Now">La hora actual en la zona del negocio, para marcarla en la agenda.</param>
public sealed record PanelWeekDto(
    DateOnly Start,
    DateOnly End,
    DateTimeOffset Now,
    IReadOnlyList<PanelWeekEmployeeDto> Employees,
    IReadOnlyList<PanelAppointmentDto> Appointments);

public sealed class PanelQueries(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmployeeRepository employees,
    IStaffUserRepository staffUsers,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    /// <summary>
    /// La agenda de un día (hora local del negocio): los empleados con su horario de ese día y las citas en todos sus
    /// estados, ordenadas por hora.
    /// </summary>
    public async Task<PanelDayDto> GetDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var range = await LoadAsync(date, date, cancellationToken);

        return new PanelDayDto(
            date,
            calendar.ToLocal(clock.GetUtcNow().UtcDateTime),
            range.Employees.Select(e => ToDto(e, date)).ToList(),
            range.Appointments);
    }

    /// <summary>
    /// La semana (de lunes a domingo, D-22) que contiene esa fecha: cada empleado con su horario de cada día y las
    /// citas de toda la semana en todos sus estados, ordenadas por hora. El panel muestra a un empleado a la vez.
    /// </summary>
    public async Task<PanelWeekDto> GetWeekAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var start = BusinessCalendar.WeekStartOf(date);
        var end = start.AddDays(6);
        var days = Enumerable.Range(0, 7).Select(start.AddDays).ToList();
        var range = await LoadAsync(start, end, cancellationToken);

        return new PanelWeekDto(
            start,
            end,
            calendar.ToLocal(clock.GetUtcNow().UtcDateTime),
            range.Employees.Select(e => new PanelWeekEmployeeDto(e.Id, e.Name,
                days.Select(day => new PanelEmployeeDayDto(day, ToDto(e.GetWorkingIntervals(day)))).ToList())).ToList(),
            range.Appointments);
    }

    /// <summary>Las citas de esos días (inclusive) y los empleados que hay que mostrar.</summary>
    private async Task<(List<Employee> Employees, List<PanelAppointmentDto> Appointments)> LoadAsync(
        DateOnly firstDay, DateOnly lastDay, CancellationToken cancellationToken)
    {
        var fromUtc = calendar.DayBoundsUtc(firstDay).StartUtc;
        var toUtc = calendar.DayBoundsUtc(lastDay).EndUtc;
        var rangeAppointments = await appointments.GetBetweenAsync(fromUtc, toUtc, cancellationToken);

        // Los empleados activos, y también los inactivos que tienen citas en el rango: una cita vieja no puede quedar
        // sin columna. Los nombres se buscan una sola vez, no una vez por cita.
        var active = await employees.GetActiveAsync(cancellationToken);
        var missingIds = rangeAppointments.Select(a => a.EmployeeId).Distinct()
            .Where(id => active.All(e => e.Id != id)).ToList();
        var rangeEmployees = active.Concat(missingIds.Count > 0
            ? await employees.GetByIdsAsync(missingIds, cancellationToken)
            : []).ToList();
        var employeeNames = rangeEmployees.ToDictionary(e => e.Id, e => e.Name);

        var serviceNames = (await services.GetByIdsAsync(rangeAppointments.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);

        var staffIds = rangeAppointments.SelectMany(a => a.History).Select(c => c.StaffUserId)
            .OfType<Guid>().Distinct().ToList();
        var staffNames = (staffIds.Count > 0 ? await staffUsers.GetByIdsAsync(staffIds, cancellationToken) : [])
            .ToDictionary(u => u.Id, u => u.Name);

        return (rangeEmployees,
            rangeAppointments.Select(a => ToDto(a, serviceNames, employeeNames, staffNames)).ToList());
    }

    private static PanelEmployeeDto ToDto(Employee employee, DateOnly date) =>
        new(employee.Id, employee.Name, ToDto(employee.GetWorkingIntervals(date)));

    private static List<TimeRangeDto> ToDto(IReadOnlyList<TimeRange> intervals) =>
        intervals.Select(i => new TimeRangeDto(i.Start, i.End)).ToList();

    private PanelAppointmentDto ToDto(
        Appointment a,
        Dictionary<Guid, string> serviceNames,
        Dictionary<Guid, string> employeeNames,
        Dictionary<Guid, string> staffNames) =>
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
            a.Customer.Phone,
            a.History.OrderBy(c => c.AtUtc)
                .Select(c => new PanelStatusChangeDto(
                    calendar.ToLocal(c.AtUtc),
                    c.Status.ToString(),
                    c.StaffUserId is { } staffId ? staffNames[staffId] : null))
                .ToList());
}
