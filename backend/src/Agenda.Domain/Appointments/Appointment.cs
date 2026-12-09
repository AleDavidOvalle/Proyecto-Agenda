using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;
using Agenda.Domain.Services;

namespace Agenda.Domain.Appointments;

public sealed class Appointment : Entity
{
    private readonly List<AppointmentSlot> _slots = [];
    private readonly List<IssuedCancellationCode> _cancellationCodes = [];

    public Guid EmployeeId { get; private set; }

    public Guid ServiceId { get; private set; }

    public DateTime StartUtc { get; private set; }

    public DateTime EndUtc { get; private set; }

    public Customer Customer { get; private set; } = null!;

    public AppointmentStatus Status { get; private set; }

    /// <summary>Los códigos de los links para cancelar, uno por correo (D-15, D-16). Solo se guardan sus hashes.</summary>
    public IReadOnlyCollection<IssuedCancellationCode> CancellationCodes => _cancellationCodes.AsReadOnly();

    /// <summary>
    /// Desde cuándo toca el recordatorio: 24 horas antes de la cita. Es null si se reservó con menos de 24 horas de
    /// anticipación: el correo de confirmación acaba de llegar y otro sobraría.
    /// </summary>
    public DateTime? ReminderDueUtc { get; private set; }

    /// <summary>Cuándo se puso el recordatorio en la bandeja de salida. Marca que ya no hay que volver a mandarlo.</summary>
    public DateTime? ReminderQueuedUtc { get; private set; }

    /// <summary>Los bloques de 15 minutos que ocupa la cita (D-03).</summary>
    public IReadOnlyCollection<AppointmentSlot> Slots => _slots.AsReadOnly();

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

        var appointment = new Appointment
        {
            EmployeeId = employee.Id,
            ServiceId = service.Id,
            StartUtc = startUtc,
            EndUtc = startUtc + service.Duration,
            Customer = customer,
            Status = AppointmentStatus.Confirmed,
        };

        var reminderDue = startUtc - BookingPolicy.ReminderLeadTime;
        appointment.ReminderDueUtc = reminderDue > nowUtc ? reminderDue : null;

        for (var slot = appointment.StartUtc; slot < appointment.EndUtc; slot += SlotGrid.SlotLength)
            appointment._slots.Add(new AppointmentSlot(employee.Id, slot));

        return appointment;
    }

    /// <summary>
    /// Crea un código para el link de cancelar y lo devuelve en claro, para ponerlo en el correo. Solo se guarda su
    /// hash: después de este momento nadie puede volver a obtener el código. Los códigos anteriores siguen sirviendo.
    /// </summary>
    public string IssueCancellationCode(DateTime nowUtc)
    {
        var code = CancellationCode.Generate();
        _cancellationCodes.Add(new IssuedCancellationCode(CancellationCode.Hash(code), nowUtc));
        return code;
    }

    /// <summary>Si el código del link es uno de los de esta cita.</summary>
    public bool MatchesCancellationCode(string code) =>
        !string.IsNullOrEmpty(code) && _cancellationCodes.Any(issued => CancellationCode.Matches(code, issued.Hash));

    /// <summary>Si toca mandar el recordatorio: la cita sigue confirmada, ya es la hora y no se ha mandado.</summary>
    public bool IsReminderDue(DateTime nowUtc) =>
        Status == AppointmentStatus.Confirmed && ReminderDueUtc <= nowUtc && ReminderQueuedUtc is null;

    /// <summary>Marca que el recordatorio ya se puso en la bandeja de salida, para no mandarlo dos veces.</summary>
    public void MarkReminderQueued(DateTime nowUtc)
    {
        if (!IsReminderDue(nowUtc))
            throw new InvalidOperationException("The reminder is not due.");

        ReminderQueuedUtc = nowUtc;
    }

    /// <summary>Regla 5: el cliente cancela con su link hasta 2 horas antes.</summary>
    public void CancelByCustomer(DateTime nowUtc)
    {
        EnsureConfirmed();
        if (nowUtc > StartUtc - BookingPolicy.CustomerCancellationLimit)
            throw new DomainException("Solo puedes cancelar hasta 2 horas antes de la cita.");

        Cancel();
    }

    /// <summary>El negocio puede cancelar en cualquier momento (por ejemplo, si el empleado se enferma).</summary>
    public void CancelByBusiness()
    {
        EnsureConfirmed();
        Cancel();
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

    private void Cancel()
    {
        Status = AppointmentStatus.Cancelled;
        foreach (var slot in _slots)
            slot.Release();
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
