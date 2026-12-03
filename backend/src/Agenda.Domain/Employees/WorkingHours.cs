using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Employees;

public sealed record WorkingHours(DayOfWeek Day, TimeRange Hours);
