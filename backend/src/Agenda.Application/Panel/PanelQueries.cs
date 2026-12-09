using Agenda.Application.Abstractions;
using Agenda.Application.Common;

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

public sealed class PanelQueries(
    IAppointmentRepository appointments,
    IServiceRepository services,
    IEmployeeRepository employees,
    BusinessCalendar calendar)
{
    /// <summary>Las citas de un día (hora local del negocio), en todos sus estados, ordenadas por hora.</summary>
    public async Task<IReadOnlyList<PanelAppointmentDto>> GetDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var (dayStartUtc, dayEndUtc) = calendar.DayBoundsUtc(date);
        var dayAppointments = await appointments.GetBetweenAsync(dayStartUtc, dayEndUtc, cancellationToken);

        // Los nombres se buscan una sola vez por servicio y por empleado, no una vez por cita. Se incluyen los
        // inactivos: una cita vieja puede ser de un servicio que ya no se ofrece.
        var serviceNames = (await services.GetByIdsAsync(dayAppointments.Select(a => a.ServiceId).Distinct().ToList(), cancellationToken))
            .ToDictionary(s => s.Id, s => s.Name);
        var employeeNames = (await employees.GetByIdsAsync(dayAppointments.Select(a => a.EmployeeId).Distinct().ToList(), cancellationToken))
            .ToDictionary(e => e.Id, e => e.Name);

        return dayAppointments
            .Select(a => new PanelAppointmentDto(
                a.Id,
                calendar.ToLocal(a.StartUtc),
                calendar.ToLocal(a.EndUtc),
                a.Status.ToString(),
                a.ServiceId,
                serviceNames[a.ServiceId],
                a.EmployeeId,
                employeeNames[a.EmployeeId],
                a.Customer.Name,
                a.Customer.Email,
                a.Customer.Phone))
            .ToList();
    }
}
