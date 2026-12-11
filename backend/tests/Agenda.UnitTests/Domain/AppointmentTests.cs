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
    private static readonly Guid StaffId = Guid.NewGuid();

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

        appointment.CancelByBusiness(StaffId, Now);

        Assert.Equal(3, appointment.Slots.Count);
        Assert.All(appointment.Slots, s => Assert.True(s.IsReleased));
    }

    [Fact]
    public void MarkNoShow_KeepsTheSlotsTaken()
    {
        var appointment = BookTomorrow();

        appointment.MarkNoShow(StaffId, Tomorrow.AddMinutes(20));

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

        appointment.CancelByBusiness(StaffId, Now);

        Assert.Equal(AppointmentStatus.Cancelled, appointment.Status);
    }

    [Fact]
    public void Cancel_AlreadyCancelled_Throws()
    {
        var appointment = BookTomorrow();
        appointment.CancelByBusiness(StaffId, Now);

        Assert.Throws<DomainException>(() => appointment.CancelByBusiness(StaffId, Now));
    }

    [Fact]
    public void MarkAttended_BeforeTheStart_Throws() =>
        Assert.Throws<DomainException>(() => BookTomorrow().MarkAttended(StaffId, Tomorrow.AddMinutes(-1)));

    [Fact]
    public void MarkNoShow_AfterTheStart_ChangesTheStatus()
    {
        var appointment = BookTomorrow();

        appointment.MarkNoShow(StaffId, Tomorrow.AddMinutes(20));

        Assert.Equal(AppointmentStatus.NoShow, appointment.Status);
        Assert.True(appointment.OccupiesTime);
    }

    [Fact]
    public void MarkAttended_ThenCancel_Throws()
    {
        var appointment = BookTomorrow();
        appointment.MarkAttended(StaffId, Tomorrow);

        Assert.Throws<DomainException>(() => appointment.CancelByCustomer(Now));
    }

    [Fact]
    public void Book_RecordsTheBookingAsTheFirstChange_ByTheCustomer()
    {
        var change = Assert.Single(BookTomorrow().History);

        Assert.Equal(AppointmentStatus.Confirmed, change.Status);
        Assert.Equal(Now, change.AtUtc);
        Assert.Null(change.StaffUserId);
    }

    [Fact]
    public void CancelByCustomer_IsRecordedWithoutAStaffUser()
    {
        var appointment = BookTomorrow();
        var cancelledAt = Now.AddHours(3);

        appointment.CancelByCustomer(cancelledAt);

        var change = appointment.History.Last();
        Assert.Equal((AppointmentStatus.Cancelled, cancelledAt, (Guid?)null), (change.Status, change.AtUtc, change.StaffUserId));
    }

    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Attended)]
    [InlineData(AppointmentStatus.NoShow)]
    public void ChangesFromThePanel_AreRecordedWithWhoAndWhen(AppointmentStatus status)
    {
        var appointment = BookTomorrow();
        var at = Tomorrow.AddMinutes(10);

        switch (status)
        {
            case AppointmentStatus.Cancelled: appointment.CancelByBusiness(StaffId, at); break;
            case AppointmentStatus.Attended: appointment.MarkAttended(StaffId, at); break;
            default: appointment.MarkNoShow(StaffId, at); break;
        }

        Assert.Equal([AppointmentStatus.Confirmed, status], appointment.History.Select(c => c.Status));
        var change = appointment.History.Last();
        Assert.Equal((at, (Guid?)StaffId), (change.AtUtc, change.StaffUserId));
    }

    [Fact]
    public void ARejectedChange_IsNotRecorded()
    {
        var appointment = BookTomorrow();

        Assert.Throws<DomainException>(() => appointment.MarkAttended(StaffId, Now));

        Assert.Single(appointment.History);
    }

    [Theory]
    [InlineData("", "ana@correo.com", "300")]
    [InlineData("Ana", "no-es-un-correo", "300")]
    [InlineData("Ana", "ana@correo.com", " ")]
    public void Customer_InvalidData_Throws(string name, string email, string phone) =>
        Assert.Throws<DomainException>(() => new Customer(name, email, phone));
}
