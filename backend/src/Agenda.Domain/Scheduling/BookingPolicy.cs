namespace Agenda.Domain.Scheduling;

/// <summary>Plazos de las reglas de negocio 4 y 5 del README, y del recordatorio.</summary>
public static class BookingPolicy
{
    public static readonly TimeSpan MinimumNotice = TimeSpan.FromHours(1);

    public static readonly TimeSpan CustomerCancellationLimit = TimeSpan.FromHours(2);

    /// <summary>El recordatorio sale 24 horas antes de la cita.</summary>
    public static readonly TimeSpan ReminderLeadTime = TimeSpan.FromHours(24);
}
