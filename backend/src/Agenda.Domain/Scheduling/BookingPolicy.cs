namespace Agenda.Domain.Scheduling;

/// <summary>Plazos de las reglas de negocio 4 y 5 del README.</summary>
public static class BookingPolicy
{
    public static readonly TimeSpan MinimumNotice = TimeSpan.FromHours(1);

    public static readonly TimeSpan CustomerCancellationLimit = TimeSpan.FromHours(2);
}
