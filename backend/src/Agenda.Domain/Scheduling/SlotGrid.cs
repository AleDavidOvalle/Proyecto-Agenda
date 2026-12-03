namespace Agenda.Domain.Scheduling;

/// <summary>La cuadrícula de turnos de 15 minutos alineados al reloj (D-05).</summary>
public static class SlotGrid
{
    public static readonly TimeSpan SlotLength = TimeSpan.FromMinutes(15);

    public static bool IsAligned(TimeSpan value) => value.Ticks % SlotLength.Ticks == 0;

    public static bool IsAligned(TimeOnly value) => IsAligned(value.ToTimeSpan());

    public static bool IsAligned(DateTime value) => IsAligned(value.TimeOfDay);
}
