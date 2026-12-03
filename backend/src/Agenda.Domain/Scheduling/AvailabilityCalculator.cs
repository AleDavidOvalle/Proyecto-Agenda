using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.Domain.Scheduling;

/// <summary>
/// Regla 1: turno libre = horario del empleado − descansos − días libres − citas ya tomadas.
/// Es una función pura: con los mismos datos siempre da el mismo resultado y no toca la base de datos.
/// </summary>
public static class AvailabilityCalculator
{
    /// <param name="date">El día en la hora local del negocio.</param>
    /// <param name="appointments">Las citas del empleado que pueden caer en ese día.</param>
    /// <returns>Las horas de inicio libres, en UTC y en orden.</returns>
    public static IReadOnlyList<DateTime> GetAvailableStarts(
        Employee employee,
        Service service,
        DateOnly date,
        IEnumerable<Appointment> appointments,
        TimeZoneInfo businessTimeZone,
        DateTime nowUtc)
    {
        if (!service.IsActive || !employee.OffersService(service.Id))
            return [];

        var earliestStartUtc = nowUtc + BookingPolicy.MinimumNotice;
        var taken = appointments.Where(a => a.EmployeeId == employee.Id && a.OccupiesTime).ToList();
        var starts = new List<DateTime>();

        foreach (var interval in employee.GetWorkingIntervals(date))
        {
            // Regla 2: el servicio tiene que caber completo antes de que termine el intervalo.
            var lastStart = interval.End.ToTimeSpan() - service.Duration;

            for (var time = interval.Start.ToTimeSpan(); time <= lastStart; time += SlotGrid.SlotLength)
            {
                var localStart = date.ToDateTime(TimeOnly.FromTimeSpan(time));

                // En zonas con horario de verano hay horas que no existen (el reloj salta de 2:00 a 3:00).
                if (businessTimeZone.IsInvalidTime(localStart))
                    continue;

                var startUtc = TimeZoneInfo.ConvertTimeToUtc(localStart, businessTimeZone);
                var endUtc = startUtc + service.Duration;

                if (startUtc < earliestStartUtc)
                    continue;
                if (taken.Any(a => a.StartUtc < endUtc && startUtc < a.EndUtc))
                    continue;

                starts.Add(startUtc);
            }
        }

        return starts;
    }
}
