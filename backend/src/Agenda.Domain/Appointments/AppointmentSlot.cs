namespace Agenda.Domain.Appointments;

/// <summary>
/// Un bloque de 15 minutos que ocupa una cita (D-03). En la base, el índice único sobre
/// (EmployeeId, StartUtc) de los bloques no liberados impide la doble reserva (D-07).
/// </summary>
public sealed class AppointmentSlot
{
    public Guid EmployeeId { get; private set; }

    public DateTime StartUtc { get; private set; }

    /// <summary>Al cancelar la cita, sus bloques se liberan en vez de borrarse (nada se borra).</summary>
    public bool IsReleased { get; private set; }

    private AppointmentSlot() { } // Para EF Core.

    internal AppointmentSlot(Guid employeeId, DateTime startUtc)
    {
        EmployeeId = employeeId;
        StartUtc = startUtc;
    }

    internal void Release() => IsReleased = true;
}
