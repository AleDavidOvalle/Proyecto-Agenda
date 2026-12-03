using Agenda.Domain.Appointments;
using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Domain;

public class AppointmentTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Tomorrow = Now.AddDays(1);
    private static readonly Customer Customer = new("Ana Pérez", "ana@correo.com", "3001234567");

    private readonly Service _service = Service.Create("Corte", TimeSpan.FromMinutes(45), 25_000m);
    private readonly Employee _employee = Employee.Create("Laura");

    public AppointmentTests() => _employee.AssignService(_service.Id);

    private Appointment BookTomorrow() => Appointment.Book(_employee, _service, Tomorrow, Customer, Now);

    [Fact]
    public void Book_ValidData_IsConfirmedAndEndsAfterTheServiceDuration()
    {
        var appointment = BookTomorrow();

        Assert.Equal(AppointmentStatus.Confirmed, appointment.Status);
        Assert.Equal(Tomorrow.AddMinutes(45), appointment.EndUtc);
        Assert.True(appointment.OccupiesTime);
    }

    [Theory]
    [InlineData(-60)] // En el pasado.
    [InlineData(45)]  // Con menos de 1 hora de anticipación.
    public void Book_TooSoon_Throws(int minutesFromNow) =>
        Assert.Throws<DomainException>(() =>
            Appointment.Book(_employee, _service, Now.AddMinutes(minutesFromNow), Customer, Now));

    [Fact]
    public void Book_ExactlyOneHourAhead_IsAllowed() =>
        Appointment.Book(_employee, _service, Now.AddHours(1), Customer, Now);

    [Fact]
    public void Book_OffTheGrid_Throws() =>
        Assert.Throws<DomainException>(() =>
            Appointment.Book(_employee, _service, Tomorrow.AddMinutes(10), Customer, Now));

    [Fact]
    public void Book_InactiveService_Throws()
    {
        _service.Deactivate();

        Assert.Throws<DomainException>(BookTomorrow);
    }

    [Fact]
    public void Book_EmployeeDoesNotOfferTheService_Throws()
    {
        _employee.UnassignService(_service.Id);

        Assert.Throws<DomainException>(BookTomorrow);
    }

    [Fact]
    public void Book_StartNotInUtc_Throws() =>
        Assert.Throws<ArgumentException>(() =>
            Appointment.Book(_employee, _service, DateTime.SpecifyKind(Tomorrow, DateTimeKind.Local), Customer, Now));

    [Fact]
    public void Book_TakesOneSlotPer15Minutes()
    {
        var slots = BookTomorrow().Slots;

        Assert.Equal([Tomorrow, Tomorrow.AddMinutes(15), Tomorrow.AddMinutes(30)], slots.Select(s => s.StartUtc));
        Assert.All(slots, s => Assert.Equal(_employee.Id, s.EmployeeId));
        Assert.All(slots, s => Assert.False(s.IsReleased));
    }

    [Fact]
    public void Cancel_ReleasesTheSlotsWithoutRemovingThem()
    {
        var appointment = BookTomorrow();

        appointment.CancelByBusiness();

        Assert.Equal(3, appointment.Slots.Count);
        Assert.All(appointment.Slots, s => Assert.True(s.IsReleased));
    }

    [Fact]
    public void MarkNoShow_KeepsTheSlotsTaken()
    {
        var appointment = BookTomorrow();

        appointment.MarkNoShow(Tomorrow.AddMinutes(20));

        Assert.All(appointment.Slots, s => Assert.False(s.IsReleased));
    }

    [Fact]
    public void CancelByCustomer_ExactlyTwoHoursBefore_IsAllowed()
    {
        var appointment = BookTomorrow();

        appointment.CancelByCustomer(Tomorrow.AddHours(-2));

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
        Assert.False(appointment.OccupiesTime);
    }

    [Fact]
    public void CancelByCustomer_LessThanTwoHoursBefore_Throws() =>
        Assert.Throws<DomainException>(() => BookTomorrow().CancelByCustomer(Tomorrow.AddMinutes(-119)));

    [Fact]
    public void CancelByBusiness_AtAnyTime_Cancels()
    {
        var appointment = BookTomorrow();

        appointment.CancelByBusiness();

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelled_Throws()
    {
        var appointment = BookTomorrow();
        appointment.CancelByBusiness();

        Assert.Throws<DomainException>(appointment.CancelByBusiness);
    }

    [Fact]
    public void MarkAttended_BeforeTheStart_Throws() =>
        Assert.Throws<DomainException>(() => BookTomorrow().MarkAttended(Tomorrow.AddMinutes(-1)));

    [Fact]
    public void MarkNoShow_AfterTheStart_ChangesTheStatus()
    {
        var appointment = BookTomorrow();

        appointment.MarkNoShow(Tomorrow.AddMinutes(20));

        Assert.Equal(AppointmentStatus.NoShow, appointment.Status);
        Assert.True(appointment.OccupiesTime);
    }

    [Fact]
    public void MarkAttended_ThenCancel_Throws()
    {
        var appointment = BookTomorrow();
        appointment.MarkAttended(Tomorrow);

        Assert.Throws<DomainException>(() => appointment.CancelByCustomer(Now));
    }

    [Theory]
    [InlineData("", "ana@correo.com", "300")]
    [InlineData("Ana", "no-es-un-correo", "300")]
    [InlineData("Ana", "ana@correo.com", " ")]
    public void Customer_InvalidData_Throws(string name, string email, string phone) =>
        Assert.Throws<DomainException>(() => new Customer(name, email, phone));
}
