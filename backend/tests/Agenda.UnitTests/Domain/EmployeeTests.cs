using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;

namespace Agenda.UnitTests.Domain;

public class EmployeeTests
{
    // El 7 de diciembre de 2026 es lunes.
    private static readonly DateOnly Monday = new(2026, 12, 7);

    private static TimeOnly T(string value) => TimeOnly.Parse(value);

    private static TimeRange Range(string start, string end) => new(T(start), T(end));

    private static Employee EmployeeWorkingMondays()
    {
        var employee = Employee.Create("Laura");
        employee.SetWorkingHours(DayOfWeek.Monday, T("09:00"), T("12:00"));
        return employee;
    }

    [Fact]
    public void GetWorkingIntervals_WorkingDay_ReturnsTheSchedule() =>
        Assert.Equal([Range("09:00", "12:00")], EmployeeWorkingMondays().GetWorkingIntervals(Monday));

    [Fact]
    public void GetWorkingIntervals_DayWithoutSchedule_IsEmpty() =>
        Assert.Empty(EmployeeWorkingMondays().GetWorkingIntervals(Monday.AddDays(1)));

    [Fact]
    public void GetWorkingIntervals_SubtractsBreaks()
    {
        var employee = EmployeeWorkingMondays();
        employee.AddBreak(DayOfWeek.Monday, T("10:00"), T("10:30"));

        Assert.Equal([Range("09:00", "10:00"), Range("10:30", "12:00")], employee.GetWorkingIntervals(Monday));
    }

    [Fact]
    public void GetWorkingIntervals_DayOff_IsEmpty()
    {
        var employee = EmployeeWorkingMondays();
        employee.AddDayOff(Monday);

        Assert.Empty(employee.GetWorkingIntervals(Monday));
        Assert.NotEmpty(employee.GetWorkingIntervals(Monday.AddDays(7)));
    }

    [Fact]
    public void GetWorkingIntervals_InactiveEmployee_IsEmpty()
    {
        var employee = EmployeeWorkingMondays();
        employee.Deactivate();

        Assert.Empty(employee.GetWorkingIntervals(Monday));
    }

    [Fact]
    public void AddBreak_OutsideTheSchedule_Throws() =>
        Assert.Throws<DomainException>(() =>
            EmployeeWorkingMondays().AddBreak(DayOfWeek.Monday, T("11:30"), T("12:30")));

    [Fact]
    public void AddBreak_OnADayWithoutSchedule_Throws() =>
        Assert.Throws<DomainException>(() =>
            EmployeeWorkingMondays().AddBreak(DayOfWeek.Tuesday, T("10:00"), T("10:30")));

    [Fact]
    public void AddBreak_OverlappingAnotherBreak_Throws()
    {
        var employee = EmployeeWorkingMondays();
        employee.AddBreak(DayOfWeek.Monday, T("10:00"), T("10:30"));

        Assert.Throws<DomainException>(() => employee.AddBreak(DayOfWeek.Monday, T("10:15"), T("10:45")));
    }

    [Fact]
    public void SetWorkingHours_LeavingABreakOutside_Throws()
    {
        var employee = EmployeeWorkingMondays();
        employee.AddBreak(DayOfWeek.Monday, T("11:00"), T("11:30"));

        Assert.Throws<DomainException>(() => employee.SetWorkingHours(DayOfWeek.Monday, T("09:00"), T("11:00")));
    }

    [Fact]
    public void SetWorkingHours_ReplacesThePreviousScheduleOfThatDay()
    {
        var employee = EmployeeWorkingMondays();

        employee.SetWorkingHours(DayOfWeek.Monday, T("14:00"), T("18:00"));

        Assert.Equal([Range("14:00", "18:00")], employee.GetWorkingIntervals(Monday));
    }

    [Fact]
    public void AssignService_Twice_KeepsOneEntry()
    {
        var employee = Employee.Create("Laura");
        var serviceId = Guid.NewGuid();

        employee.AssignService(serviceId);
        employee.AssignService(serviceId);

        Assert.Single(employee.ServiceIds);
        Assert.True(employee.OffersService(serviceId));
    }

    [Fact]
    public void EnsureCanServe_RequiresAnActiveEmployeeWhoOffersTheService()
    {
        var serviceId = Guid.NewGuid();
        var employee = Employee.Create("Laura");
        Assert.Equal("El empleado no presta este servicio.",
            Assert.Throws<DomainException>(() => employee.EnsureCanServe(serviceId)).Message);

        employee.AssignService(serviceId);
        employee.EnsureCanServe(serviceId);

        employee.Deactivate();
        Assert.Equal("Este empleado ya no atiende citas. Elige otro.",
            Assert.Throws<DomainException>(() => employee.EnsureCanServe(serviceId)).Message);
    }

    [Fact]
    public void WorksDuring_OnlyWhenTheRangeFitsTheScheduleWithoutBreaksOrDayOff()
    {
        var monday = new DateOnly(2026, 12, 14);
        var employee = Employee.Create("Laura");
        employee.SetWorkingHours(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(18, 0));
        employee.AddBreak(DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(13, 0));

        Assert.True(employee.WorksDuring(monday, new TimeOnly(9, 0), new TimeOnly(9, 30)));
        Assert.True(employee.WorksDuring(monday, new TimeOnly(17, 30), new TimeOnly(18, 0)));
        Assert.False(employee.WorksDuring(monday, new TimeOnly(11, 45), new TimeOnly(12, 15))); // Pisa el descanso.
        Assert.False(employee.WorksDuring(monday, new TimeOnly(17, 45), new TimeOnly(18, 15))); // Se sale del horario.
        Assert.False(employee.WorksDuring(monday.AddDays(1), new TimeOnly(9, 0), new TimeOnly(9, 30))); // No trabaja.

        employee.AddDayOff(monday);
        Assert.False(employee.WorksDuring(monday, new TimeOnly(9, 0), new TimeOnly(9, 30)));
    }
}
