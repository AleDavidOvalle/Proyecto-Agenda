using Agenda.Domain.Common;

namespace Agenda.Domain.Scheduling;

/// <summary>Un rango de horas dentro de un día, en la hora local del negocio. Es inmutable.</summary>
public sealed record TimeRange
{
    public TimeOnly Start { get; }

    public TimeOnly End { get; }

    public TimeRange(TimeOnly start, TimeOnly end)
    {
        if (start >= end)
            throw new DomainException("La hora de inicio debe ser anterior a la hora de fin.");
        if (!SlotGrid.IsAligned(start) || !SlotGrid.IsAligned(end))
            throw new DomainException("Las horas deben ir en bloques de 15 minutos (:00, :15, :30 o :45).");

        Start = start;
        End = end;
    }

    public bool Contains(TimeRange other) => Start <= other.Start && other.End <= End;

    public bool Overlaps(TimeRange other) => Start < other.End && other.Start < End;

    /// <summary>Lo que queda de este rango al quitarle <paramref name="other"/>: cero, uno o dos rangos.</summary>
    public IEnumerable<TimeRange> Subtract(TimeRange other)
    {
        if (!Overlaps(other))
        {
            yield return this;
            yield break;
        }

        if (Start < other.Start)
            yield return new TimeRange(Start, other.Start);
        if (other.End < End)
            yield return new TimeRange(other.End, End);
    }
}
