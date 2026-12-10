using Agenda.Domain.Common;
using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Employees;

public sealed class Employee : Entity
{
    // Las listas son privadas: desde afuera solo se leen, y se cambian por los métodos que validan las reglas.
    private readonly List<Guid> _serviceIds = [];
    private readonly List<WorkingHours> _workingHours = [];
    private readonly List<BreakTime> _breaks = [];
    private readonly List<DateOnly> _daysOff = [];

    public string Name { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<Guid> ServiceIds => _serviceIds.AsReadOnly();

    public IReadOnlyCollection<WorkingHours> WorkingHours => _workingHours.AsReadOnly();

    public IReadOnlyCollection<BreakTime> Breaks => _breaks.AsReadOnly();

    public IReadOnlyCollection<DateOnly> DaysOff => _daysOff.AsReadOnly();

    private Employee() { } // Para EF Core.

    public static Employee Create(string name)
    {
        var employee = new Employee { IsActive = true };
        employee.Rename(name);
        return employee;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("El empleado necesita un nombre.");

        Name = name.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    public void AssignService(Guid serviceId)
    {
        if (!_serviceIds.Contains(serviceId))
            _serviceIds.Add(serviceId);
    }

    public void UnassignService(Guid serviceId) => _serviceIds.Remove(serviceId);

    public bool OffersService(Guid serviceId) => _serviceIds.Contains(serviceId);

    /// <summary>Solo un empleado activo y que presta el servicio puede recibir una reserva de ese servicio.</summary>
    public void EnsureCanServe(Guid serviceId)
    {
        if (!IsActive)
            throw new DomainException("Este empleado ya no atiende citas. Elige otro.");
        if (!OffersService(serviceId))
            throw new DomainException("El empleado no presta este servicio.");
    }

    public void SetWorkingHours(DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        var hours = new TimeRange(start, end);
        if (_breaks.Any(b => b.Day == day && !hours.Contains(b.Range)))
            throw new DomainException("Hay descansos que quedarían fuera del nuevo horario. Quítalos primero.");

        _workingHours.RemoveAll(w => w.Day == day);
        _workingHours.Add(new WorkingHours(day, hours));
    }

    /// <summary>Deja de trabajar ese día de la semana; sus descansos se quitan con el horario.</summary>
    public void ClearWorkingHours(DayOfWeek day)
    {
        _workingHours.RemoveAll(w => w.Day == day);
        _breaks.RemoveAll(b => b.Day == day);
    }

    public void AddBreak(DayOfWeek day, TimeOnly start, TimeOnly end)
    {
        var range = new TimeRange(start, end);
        var hours = _workingHours.SingleOrDefault(w => w.Day == day)
            ?? throw new DomainException("No se puede agregar un descanso en un día que el empleado no trabaja.");

        if (!hours.Hours.Contains(range))
            throw new DomainException("El descanso debe quedar dentro del horario de ese día.");
        if (_breaks.Any(b => b.Day == day && b.Range.Overlaps(range)))
            throw new DomainException("El descanso se cruza con otro descanso del mismo día.");

        _breaks.Add(new BreakTime(day, range));
    }

    public void RemoveBreak(DayOfWeek day, TimeOnly start) =>
        _breaks.RemoveAll(b => b.Day == day && b.Range.Start == start);

    public void AddDayOff(DateOnly date)
    {
        if (!_daysOff.Contains(date))
            _daysOff.Add(date);
    }

    public void RemoveDayOff(DateOnly date) => _daysOff.Remove(date);

    /// <summary>
    /// Si el rango cabe completo en el horario de esa fecha (sin descansos ni día libre). Un rango que pasa de la
    /// medianoche (<paramref name="end"/> antes que <paramref name="start"/>) nunca cabe.
    /// </summary>
    public bool WorksDuring(DateOnly date, TimeOnly start, TimeOnly end) =>
        start < end && GetWorkingIntervals(date).Any(i => i.Start <= start && end <= i.End);

    /// <summary>
    /// Los rangos en que el empleado atiende esa fecha: su horario menos los descansos y los días libres
    /// (primera parte de la regla 1). Todavía no descuenta las citas.
    /// </summary>
    public IReadOnlyList<TimeRange> GetWorkingIntervals(DateOnly date)
    {
        if (!IsActive || _daysOff.Contains(date))
            return [];

        var hours = _workingHours.SingleOrDefault(w => w.Day == date.DayOfWeek);
        if (hours is null)
            return [];

        IEnumerable<TimeRange> intervals = [hours.Hours];
        foreach (var breakTime in _breaks.Where(b => b.Day == date.DayOfWeek))
            intervals = intervals.SelectMany(i => i.Subtract(breakTime.Range));

        return intervals.OrderBy(i => i.Start).ToList();
    }
}
