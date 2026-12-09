using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.UnitTests.Domain;

public class ReminderTests
{
    private static readonly DateTime Now = new(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);

    private static Appointment BookAt(DateTime startUtc)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        return Appointment.Book(employee, service, startUtc, new Customer("Ana", "ana@correo.com", "300"), Now);
    }

    [Fact]
    public void Book_MoreThan24HoursAhead_SchedulesTheReminder24HoursBefore()
    {
        var appointment = BookAt(Now.AddDays(3));

        Assert.Equal(Now.AddDays(2), appointment.ReminderDueUtc);
        Assert.False(appointment.IsReminderDue(Now.AddDays(2).AddMinutes(-1)));
        Assert.True(appointment.IsReminderDue(Now.AddDays(2)));
    }

    [Fact]
    public void Book_LessThan24HoursAhead_HasNoReminder()
    {
        // El correo de confirmación acaba de llegar: un recordatorio enseguida sobraría.
        var appointment = BookAt(Now.AddHours(5));

        Assert.Null(appointment.ReminderDueUtc);
        Assert.False(appointment.IsReminderDue(Now.AddHours(4)));
    }

    [Fact]
    public void MarkReminderQueued_IsNotDueAnymore()
    {
        var appointment = BookAt(Now.AddDays(3));
        var due = Now.AddDays(2);

        appointment.MarkReminderQueued(due);

        Assert.Equal(due, appointment.ReminderQueuedUtc);
        Assert.False(appointment.IsReminderDue(due.AddMinutes(5)));
        Assert.Throws<InvalidOperationException>(() => appointment.MarkReminderQueued(due.AddMinutes(5)));
    }

    [Fact]
    public void ACancelledAppointment_GetsNoReminder()
    {
        var appointment = BookAt(Now.AddDays(3));

        appointment.CancelByCustomer(Now);

        Assert.False(appointment.IsReminderDue(Now.AddDays(2)));
    }
}
