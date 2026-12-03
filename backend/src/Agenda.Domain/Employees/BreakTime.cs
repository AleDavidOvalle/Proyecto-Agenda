using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Employees;

public sealed record BreakTime(DayOfWeek Day, TimeRange Range)
{
    private BreakTime() : this(default, null!) { } // Para EF Core.
}
