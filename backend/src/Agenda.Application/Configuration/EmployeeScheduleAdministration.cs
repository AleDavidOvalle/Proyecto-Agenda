using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Application.Panel;
using Agenda.Domain.Common;
using Agenda.Domain.Employees;

namespace Agenda.Application.Configuration;

/// <summary>Un día de la semana en que el empleado trabaja, con sus descansos (hora local del negocio).</summary>
public sealed record WorkingDayDto(DayOfWeek Day, TimeOnly Start, TimeOnly End, IReadOnlyList<TimeRangeDto> Breaks);

/// <param name="Days">Solo los días que trabaja; los que no están, no trabaja.</param>
/// <param name="DaysOff">Los días libres de hoy en adelante.</param>
/// <param name="Version">La versión del empleado (D-27): el horario está en su fila, así que cambia con cualquier cambio
/// suyo, también al agregar o quitar un día libre.</param>
public sealed record EmployeeScheduleDto(
    Guid EmployeeId,
    string EmployeeName,
    IReadOnlyList<WorkingDayDto> Days,
    IReadOnlyList<DateOnly> DaysOff,
    string Version);

/// <param name="Days">La semana completa: los días que no están quedan sin horario.</param>
/// <param name="Version">La versión que se leyó (D-27).</param>
public sealed record SaveScheduleCommand(IReadOnlyList<WorkingDayDto> Days, string? Version);

/// <summary>
/// El horario de cada empleado (D-21). La semana se guarda completa y se aplica con los métodos de la entidad, día por
/// día, así que sus reglas (bloques de 15 minutos, descansos dentro del horario y sin cruzarse) siguen valiendo. Los días
/// libres van de a uno. Si un cambio deja por fuera citas confirmadas que antes cabían, responde 409 con la lista.
/// </summary>
public sealed class EmployeeScheduleAdministration(
    IEmployeeRepository employees,
    PendingAppointments pendingAppointments,
    BusinessCalendar calendar,
    TimeProvider clock,
    IEntityVersions versions)
{
    public async Task<EmployeeScheduleDto> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
        ToDto(await FindAsync(employeeId, cancellationToken));

    public async Task<EmployeeScheduleDto> SaveAsync(Guid employeeId, SaveScheduleCommand command, CancellationToken cancellationToken)
    {
        if (command.Days.GroupBy(d => d.Day).Any(g => g.Count() > 1))
            throw new DomainException("Cada día de la semana puede aparecer una sola vez.");

        var employee = await FindAsync(employeeId, cancellationToken);
        versions.Expect(employee, command.Version);
        await ChangeAsync(employee, () =>
        {
            foreach (var day in Enum.GetValues<DayOfWeek>())
                employee.ClearWorkingHours(day); // También quita los descansos de ese día.
            foreach (var day in command.Days)
            {
                employee.SetWorkingHours(day.Day, day.Start, day.End);
                foreach (var pause in day.Breaks)
                    employee.AddBreak(day.Day, pause.Start, pause.End);
            }
        }, count => $"Con este horario, {employee.Name} tendría {count} por fuera. Cancélalas primero desde la agenda.",
        cancellationToken);
        return ToDto(employee);
    }

    public async Task<EmployeeScheduleDto> AddDayOffAsync(Guid employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        if (date < Today())
            throw new DomainException("No se puede dar un día libre en una fecha que ya pasó.");

        var employee = await FindAsync(employeeId, cancellationToken);
        await ChangeAsync(employee, () => employee.AddDayOff(date),
            count => $"{employee.Name} tiene {count} ese día. Cancélalas primero desde la agenda.", cancellationToken);
        return ToDto(employee);
    }

    /// <summary>Quitar un día libre solo agrega horas: no puede dejar citas por fuera.</summary>
    public async Task<EmployeeScheduleDto> RemoveDayOffAsync(Guid employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(employeeId, cancellationToken);
        employee.RemoveDayOff(date);
        await employees.SaveChangesAsync(cancellationToken);
        return ToDto(employee);
    }

    /// <summary>
    /// Aplica el cambio y lo guarda solo si ninguna cita confirmada que cabía queda por fuera. Se comparan las que
    /// cabían antes: si una ya estaba por fuera (por ejemplo, datos viejos), no bloquea un cambio que no tiene que ver.
    /// Si se rechaza, no se guarda nada: el empleado cambiado en memoria se descarta con la petición.
    /// </summary>
    private async Task ChangeAsync(
        Employee employee, Action change, Func<string, string> message, CancellationToken cancellationToken)
    {
        var pending = await pendingAppointments.GetAsync(employee.Id, cancellationToken);
        var fittingBefore = pending.Where(a => pendingAppointments.Fits(employee, a)).ToList();

        change();

        var leftOut = fittingBefore.Where(a => !pendingAppointments.Fits(employee, a)).ToList();
        if (leftOut.Count > 0)
        {
            throw new AppointmentsInTheWayException(
                message(PendingAppointments.Count(leftOut.Count)),
                await pendingAppointments.DescribeAsync(leftOut, cancellationToken));
        }

        await employees.SaveChangesAsync(cancellationToken);
    }

    private DateOnly Today() => calendar.LocalDateOf(clock.GetUtcNow().UtcDateTime);

    private async Task<Employee> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await employees.GetAsync(id, cancellationToken) ?? throw new NotFoundException("El empleado no existe.");

    private EmployeeScheduleDto ToDto(Employee employee)
    {
        var days = employee.WorkingHours
            .OrderBy(w => ((int)w.Day + 6) % 7) // De lunes a domingo.
            .Select(w => new WorkingDayDto(w.Day, w.Hours.Start, w.Hours.End,
                employee.Breaks.Where(b => b.Day == w.Day).OrderBy(b => b.Range.Start)
                    .Select(b => new TimeRangeDto(b.Range.Start, b.Range.End)).ToList()))
            .ToList();
        var today = Today();
        var daysOff = employee.DaysOff.Where(d => d >= today).Order().ToList();
        return new EmployeeScheduleDto(employee.Id, employee.Name, days, daysOff, versions.Of(employee));
    }
}
