namespace Agenda.Domain.Appointments;

/// <summary>
/// Un cambio de estado de una cita, con quién lo hizo y cuándo (D-24). La reserva es el primero: la cita queda
/// confirmada. Nada se borra: el historial solo crece.
/// </summary>
public sealed class AppointmentStatusChange
{
    /// <summary>El estado en que quedó la cita.</summary>
    public AppointmentStatus Status { get; private set; }

    public DateTime AtUtc { get; private set; }

    /// <summary>El usuario del panel que hizo el cambio; null si lo hizo el cliente (al reservar o con su link).</summary>
    public Guid? StaffUserId { get; private set; }

    private AppointmentStatusChange() { } // Para EF Core.

    internal AppointmentStatusChange(AppointmentStatus status, DateTime atUtc, Guid? staffUserId)
    {
        Status = status;
        AtUtc = atUtc;
        StaffUserId = staffUserId;
    }
}
