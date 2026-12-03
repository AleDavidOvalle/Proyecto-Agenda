using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Employees;

public sealed record BreakTime(DayOfWeek Day, TimeRange Range);
