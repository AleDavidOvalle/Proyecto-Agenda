using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;
using Agenda.Domain.Services;

namespace Agenda.Domain.Appointments;

public sealed class Appointment : Entity
{
    public Guid EmployeeId { get; private set; }

    public Guid ServiceId { get; private set; }

    public DateTime StartUtc { get; private set; }

    public DateTime EndUtc { get; private set; }

    public Customer Customer { get; private set; } = null!;

    public AppointmentStatus Status { get; private set; }

    /// <summary>Una cita cancelada libera su horario; las demás lo siguen ocupando.</summary>
    public bool OccupiesTime => Status != AppointmentStatus.Cancelled;

    private Appointment() { } // Para EF Core.

    /// <summary>
    /// Crea una cita confirmada. <paramref name="nowUtc"/> llega como parámetro en vez de leer el reloj aquí,
    /// para que las pruebas puedan fijar la hora.
    /// </summary>
    public static Appointment Book(Employee employee, Service service, DateTime startUtc, Customer customer, DateTime nowUtc)
    {
        if (startUtc.Kind != DateTimeKind.Utc)
            throw new ArgumentException("The start must be in UTC.", nameof(startUtc));
        if (!service.IsActive)
            throw new DomainException("Este servicio ya no está disponible.");
        if (!employee.IsActive || !employee.OffersService(service.Id))
            throw new DomainException("El empleado no presta este servicio.");
        if (!SlotGrid.IsAligned(startUtc))
            throw new DomainException("La cita debe empezar en un turno de 15 minutos.");
        if (startUtc < nowUtc + BookingPolicy.MinimumNotice)
            throw new DomainException("Las citas se reservan con al menos 1 hora de anticipación.");

        return new Appointment
        {
            EmployeeId = employee.Id,
            ServiceId = service.Id,
            StartUtc = startUtc,
            EndUtc = startUtc + service.Duration,
            Customer = customer,
            Status = AppointmentStatus.Confirmed,
        };
    }

    /// <summary>Los bloques de 15 minutos que ocupa la cita (D-03): uno por fila en la tabla con índice único.</summary>
    public IReadOnlyList<DateTime> GetSlotStarts()
    {
        var slots = new List<DateTime>();
        for (var slot = StartUtc; slot < EndUtc; slot += SlotGrid.SlotLength)
            slots.Add(slot);
        return slots;
    }

    /// <summary>Regla 5: el cliente cancela con su link hasta 2 horas antes.</summary>
    public void CancelByCustomer(DateTime nowUtc)
    {
        EnsureConfirmed();
        if (nowUtc > StartUtc - BookingPolicy.CustomerCancellationLimit)
            throw new DomainException("Solo puedes cancelar hasta 2 horas antes de la cita.");

        Status = AppointmentStatus.Cancelled;
    }

    /// <summary>El negocio puede cancelar en cualquier momento (por ejemplo, si el empleado se enferma).</summary>
    public void CancelByBusiness()
    {
        EnsureConfirmed();
        Status = AppointmentStatus.Cancelled;
    }

    public void MarkAttended(DateTime nowUtc)
    {
        EnsureConfirmed();
        EnsureStarted(nowUtc);
        Status = AppointmentStatus.Attended;
    }

    public void MarkNoShow(DateTime nowUtc)
    {
        EnsureConfirmed();
        EnsureStarted(nowUtc);
        Status = AppointmentStatus.NoShow;
    }

    // Atendida, no asistió y cancelada son estados finales: de ahí la cita ya no cambia.
    private void EnsureConfirmed()
    {
        if (Status != AppointmentStatus.Confirmed)
            throw new DomainException("Solo se puede cambiar una cita que está confirmada.");
    }

    private void EnsureStarted(DateTime nowUtc)
    {
        if (nowUtc < StartUtc)
            throw new DomainException("La cita todavía no ha empezado.");
    }
}
