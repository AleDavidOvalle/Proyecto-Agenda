using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;
using Agenda.Domain.Services;

namespace Agenda.Application.Availability;

/// <summary>Un turno libre. <c>Start</c> va en la hora local del negocio, con su desfase (ej. -05:00).</summary>
public sealed record AvailableSlotDto(Guid EmployeeId, string EmployeeName, DateTimeOffset Start);

public sealed class AvailabilityQueries(
    IServiceRepository services,
    IEmployeeRepository employees,
    IAppointmentRepository appointments,
    BusinessCalendar calendar,
    TimeProvider clock)
{
    /// <param name="employeeId">El empleado elegido, o null para "cualquiera".</param>
    public async Task<IReadOnlyList<AvailableSlotDto>> GetAvailableSlotsAsync(
        Guid serviceId, DateOnly date, Guid? employeeId, CancellationToken cancellationToken)
    {
        var service = await services.GetAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("El servicio no existe.");

        var candidates = await GetCandidatesAsync(service, employeeId, cancellationToken);
        var slots = new List<AvailableSlotDto>();

        foreach (var employee in candidates)
        {
            var starts = await GetAvailableStartsAsync(employee, service, date, cancellationToken);
            slots.AddRange(starts.Select(start => new AvailableSlotDto(employee.Id, employee.Name, calendar.ToLocal(start))));
        }

        return slots.OrderBy(s => s.Start).ThenBy(s => s.EmployeeName).ToList();
    }

    internal async Task<IReadOnlyList<Employee>> GetCandidatesAsync(
        Service service, Guid? employeeId, CancellationToken cancellationToken)
    {
        if (employeeId is null)
            return await employees.GetActiveOfferingAsync(service.Id, cancellationToken);

        var employee = await employees.GetAsync(employeeId.Value, cancellationToken)
            ?? throw new NotFoundException("El empleado no existe.");
        employee.EnsureCanServe(service.Id);
        return [employee];
    }

    internal async Task<IReadOnlyList<DateTime>> GetAvailableStartsAsync(
        Employee employee, Service service, DateOnly date, CancellationToken cancellationToken)
    {
        var (dayStartUtc, dayEndUtc) = calendar.DayBoundsUtc(date);
        var taken = await appointments.GetForEmployeeAsync(employee.Id, dayStartUtc, dayEndUtc, cancellationToken);

        return AvailabilityCalculator.GetAvailableStarts(
            employee, service, date, taken, calendar.TimeZone, clock.GetUtcNow().UtcDateTime);
    }
}
