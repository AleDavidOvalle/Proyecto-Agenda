using Agenda.Domain.Appointments;

namespace Agenda.Application.Abstractions;

public interface IAppointmentRepository
{
    /// <summary>Una cita con sus bloques, para cambiarla.</summary>
    Task<Appointment?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Las citas del empleado que se cruzan con el rango, sin importar su estado.</summary>
    Task<IReadOnlyList<Appointment>> GetForEmployeeAsync(
        Guid employeeId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>Las citas confirmadas del empleado que empiezan desde ese momento, ordenadas por hora.</summary>
    Task<IReadOnlyList<Appointment>> GetConfirmedForEmployeeFromAsync(
        Guid employeeId, DateTime fromUtc, CancellationToken cancellationToken);

    /// <summary>Todas las citas que se cruzan con el rango, de cualquier empleado y estado, ordenadas por hora.</summary>
    Task<IReadOnlyList<Appointment>> GetBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken);

    /// <summary>Las citas a las que ya les toca el recordatorio (ver <see cref="Appointment.IsReminderDue"/>).</summary>
    Task<IReadOnlyList<Appointment>> GetDueForReminderAsync(DateTime nowUtc, int max, CancellationToken cancellationToken);

    void Add(Appointment appointment);

    /// <summary>
    /// Guarda los cambios. Si otra reserva tomó el mismo bloque primero, la base de datos la rechaza
    /// y se lanza <see cref="Common.SlotUnavailableException"/>.
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
