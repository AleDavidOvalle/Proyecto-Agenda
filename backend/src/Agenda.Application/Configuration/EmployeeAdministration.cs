using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Employees;

namespace Agenda.Application.Configuration;

/// <summary>Un empleado como lo ve el panel: también los inactivos, con los servicios que presta.</summary>
public sealed record AdminEmployeeDto(Guid Id, string Name, bool IsActive, IReadOnlyList<Guid> ServiceIds);

public sealed record SaveEmployeeCommand(string Name, IReadOnlyList<Guid> ServiceIds);

/// <summary>
/// El negocio administra sus empleados desde el panel (D-21). Nada se borra: un empleado se desactiva, y solo si no
/// tiene citas confirmadas por delante (si las tiene, 409 con la lista). Quitarle un servicio no toca sus citas ya
/// reservadas: solo deja de recibir reservas nuevas de ese servicio, igual que al desactivar un servicio.
/// </summary>
public sealed class EmployeeAdministration(
    IEmployeeRepository employees,
    IServiceRepository services,
    IAppointmentRepository appointments,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<AdminEmployeeDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await employees.GetAllAsync(cancellationToken)).Select(ToDto).ToList();

    public async Task<AdminEmployeeDto> CreateAsync(SaveEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = Employee.Create(command.Name);
        await SetServicesAsync(employee, command.ServiceIds, cancellationToken);
        employees.Add(employee);
        await employees.SaveChangesAsync(cancellationToken);
        return ToDto(employee);
    }

    /// <summary>Cambia el nombre y deja exactamente los servicios indicados.</summary>
    public async Task<AdminEmployeeDto> UpdateAsync(Guid id, SaveEmployeeCommand command, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(id, cancellationToken);
        employee.Rename(command.Name);
        await SetServicesAsync(employee, command.ServiceIds, cancellationToken);
        await employees.SaveChangesAsync(cancellationToken);
        return ToDto(employee);
    }

    public async Task<AdminEmployeeDto> ActivateAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(id, cancellationToken);
        employee.Activate();
        await employees.SaveChangesAsync(cancellationToken);
        return ToDto(employee);
    }

    public async Task<AdminEmployeeDto> DeactivateAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await FindAsync(id, cancellationToken);

        var now = clock.GetUtcNow().UtcDateTime;
        var pending = await appointments.GetConfirmedForEmployeeFromAsync(employee.Id, now, cancellationToken);
        if (pending.Count > 0)
        {
            var count = pending.Count == 1 ? "1 cita confirmada" : $"{pending.Count} citas confirmadas";
            throw new AppointmentsInTheWayException(
                $"{employee.Name} tiene {count} por delante. Cancélalas primero desde la agenda.",
                await DescribeAsync(pending, cancellationToken));
        }

        employee.Deactivate();
        await employees.SaveChangesAsync(cancellationToken);
        return ToDto(employee);
    }

    private async Task SetServicesAsync(Employee employee, IReadOnlyList<Guid> serviceIds, CancellationToken cancellationToken)
    {
        var wanted = serviceIds.Distinct().ToList();
        var found = await services.GetByIdsAsync(wanted, cancellationToken);
        if (found.Count != wanted.Count)
            throw new DomainException("Uno de los servicios elegidos no existe.");

        foreach (var serviceId in employee.ServiceIds.Except(wanted).ToList())
            employee.UnassignService(serviceId);
        foreach (var serviceId in wanted)
            employee.AssignService(serviceId);
    }

    private async Task<IReadOnlyList<AppointmentInTheWayDto>> DescribeAsync(
        IReadOnlyList<Domain.Appointments.Appointment> pending, CancellationToken cancellationToken)
    {
        var names = (await services.GetByIdsAsync(pending.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);
        return pending
            .Select(a => new AppointmentInTheWayDto(
                a.Id, calendar.ToLocal(a.StartUtc), calendar.ToLocal(a.EndUtc), names[a.ServiceId], a.Customer.Name))
            .ToList();
    }

    private async Task<Employee> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await employees.GetAsync(id, cancellationToken) ?? throw new NotFoundException("El empleado no existe.");

    private static AdminEmployeeDto ToDto(Employee e) => new(e.Id, e.Name, e.IsActive, e.ServiceIds.ToList());
}
