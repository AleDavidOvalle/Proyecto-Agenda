using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Employees;

public sealed record WorkingHours(DayOfWeek Day, TimeRange Hours)
{
    private WorkingHours() : this(default, null!) { } // Para EF Core.
}
