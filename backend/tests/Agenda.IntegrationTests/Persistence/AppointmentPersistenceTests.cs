using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;

namespace Agenda.IntegrationTests.Persistence;

public class AppointmentPersistenceTests(SqlServerFixture fixture) : IClassFixture<SqlServerFixture>
{
    private static readonly DateTime Now = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime TenAm = new(2026, 12, 7, 15, 0, 0, DateTimeKind.Utc); // 10:00 en Bogotá.

    private static Customer CustomerNamed(string name) => new(name, "cliente@correo.com", "3001234567");

    /// <summary>Cada prueba usa su propio empleado y servicio, para no chocar con las demás.</summary>
    private async Task<(Employee Employee, Service Service)> SeedAsync(int minutes = 30)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(minutes), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);

        await using var db = fixture.CreateContext();
        db.AddRange(service, employee);
        await db.SaveChangesAsync();
        return (employee, service);
    }

    private async Task<StaffUser> SeedStaffUserAsync(string name)
    {
        var user = StaffUser.Create($"{Guid.NewGuid():N}@barberia.com", name, "hash", StaffRole.Staff);
        await using var db = fixture.CreateContext();
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task SaveAsync(Appointment appointment)
    {
        await using var db = fixture.CreateContext();
        db.Appointments.Add(appointment);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Appointment_IsSavedAndReadBackComplete()
    {
        var (employee, service) = await SeedAsync(minutes: 45);
        var appointment = Appointment.Book(employee, service, TenAm, CustomerNamed("Ana"), Now);
        await SaveAsync(appointment);

        await using var db = fixture.CreateContext();
        var loaded = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);

        Assert.Equal("Ana", loaded.Customer.Name);
        Assert.Equal(AppointmentStatus.Confirmed, loaded.Status);
        Assert.Equal(TenAm, loaded.StartUtc);
        Assert.Equal(DateTimeKind.Utc, loaded.StartUtc.Kind);
        Assert.Equal(3, loaded.Slots.Count);
    }

    [Fact]
    public async Task History_IsSavedAndReadBackWithWhoAndWhen()
    {
        var (employee, service) = await SeedAsync();
        var staff = await SeedStaffUserAsync("Marta");
        var appointment = Appointment.Book(employee, service, TenAm, CustomerNamed("Ana"), Now);
        await SaveAsync(appointment);

        await using (var db = fixture.CreateContext())
        {
            var loaded = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);
            loaded.CancelByBusiness(staff.Id, Now.AddHours(2));
            await db.SaveChangesAsync();
        }

        await using var check = fixture.CreateContext();
        var history = (await check.Appointments.SingleAsync(a => a.Id == appointment.Id)).History
            .OrderBy(c => c.AtUtc).Select(c => (c.Status, c.AtUtc, c.StaffUserId));
        Assert.Equal(
            [(AppointmentStatus.Confirmed, Now, (Guid?)null), (AppointmentStatus.Cancelled, Now.AddHours(2), (Guid?)staff.Id)],
            history);
    }

    [Fact]
    public async Task OverlappingAppointment_IsRejectedByTheDatabase()
    {
        var (employee, service) = await SeedAsync();
        await SaveAsync(Appointment.Book(employee, service, TenAm, CustomerNamed("Ana"), Now));

        // El dominio no la rechaza porque no conoce las otras citas: la que la rechaza es la base de datos.
        var overlapping = Appointment.Book(employee, service, TenAm.AddMinutes(15), CustomerNamed("Beto"), Now);

        await Assert.ThrowsAsync<DbUpdateException>(() => SaveAsync(overlapping));
    }

    [Fact]
    public async Task TwoCustomersBookingTheSameSlotAtTheSameTime_OnlyOneSucceeds()
    {
        var (employee, service) = await SeedAsync();
        var bookings = Enumerable.Range(1, 10)
            .Select(i => Appointment.Book(employee, service, TenAm, CustomerNamed($"Cliente {i}"), Now))
            .ToList();

        // Diez reservas del mismo turno, enviadas a la vez y cada una con su propia conexión.
        var results = await Task.WhenAll(bookings.Select(async booking =>
        {
            try
            {
                await SaveAsync(booking);
                return true;
            }
            catch (DbUpdateException)
            {
                return false;
            }
        }));

        Assert.Equal(1, results.Count(saved => saved));
    }

    [Fact]
    public async Task TwoChangesToTheSameAppointment_TheSecondIsRejectedByTheDatabase()
    {
        // D-23: los dos leen la cita confirmada; uno la cancela y guarda, y el otro le marca el recordatorio. Sin la
        // versión, el segundo UPDATE se guardaba igual, porque toca otra columna.
        var (employee, service) = await SeedAsync();
        var appointment = Appointment.Book(employee, service, TenAm, CustomerNamed("Ana"), Now);
        await SaveAsync(appointment);

        await using var customer = fixture.CreateContext();
        await using var reminder = fixture.CreateContext();
        var seenByCustomer = await customer.Appointments.SingleAsync(a => a.Id == appointment.Id);
        var seenByReminder = await reminder.Appointments.SingleAsync(a => a.Id == appointment.Id);

        seenByCustomer.CancelByCustomer(Now);
        await customer.SaveChangesAsync();

        seenByReminder.MarkReminderQueued(TenAm.AddHours(-23)); // Ya le toca: faltan menos de 24 horas.
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => reminder.SaveChangesAsync());

        await using var db = fixture.CreateContext();
        var stored = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);
        Assert.Equal(AppointmentStatus.Cancelled, stored.Status);
        Assert.Null(stored.ReminderQueuedUtc);
    }

    [Fact]
    public async Task CancelledAppointment_FreesItsSlotsWithoutDeletingThem()
    {
        var (employee, service) = await SeedAsync();
        var staff = await SeedStaffUserAsync("Marta");
        var first = Appointment.Book(employee, service, TenAm, CustomerNamed("Ana"), Now);
        await SaveAsync(first);

        await using (var db = fixture.CreateContext())
        {
            var loaded = await db.Appointments.SingleAsync(a => a.Id == first.Id);
            loaded.CancelByBusiness(staff.Id, Now);
            await db.SaveChangesAsync();
        }

        await SaveAsync(Appointment.Book(employee, service, TenAm, CustomerNamed("Beto"), Now));

        await using var check = fixture.CreateContext();
        var appointments = await check.Appointments.Where(a => a.EmployeeId == employee.Id).ToListAsync();
        Assert.Equal(2, appointments.Count);
        Assert.All(appointments.Single(a => a.Id == first.Id).Slots, s => Assert.True(s.IsReleased));
    }

    [Fact]
    public async Task Employee_ScheduleIsSavedAndReadBack()
    {
        var monday = new DateOnly(2026, 12, 7);
        var (employee, service) = await SeedAsync();

        await using (var db = fixture.CreateContext())
        {
            var loaded = await db.Employees.SingleAsync(e => e.Id == employee.Id);
            loaded.SetWorkingHours(DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(12, 0));
            loaded.AddBreak(DayOfWeek.Monday, new TimeOnly(10, 0), new TimeOnly(10, 30));
            loaded.AddDayOff(monday.AddDays(7));
            await db.SaveChangesAsync();
        }

        await using var check = fixture.CreateContext();
        var reloaded = await check.Employees.SingleAsync(e => e.Id == employee.Id);

        Assert.True(reloaded.OffersService(service.Id));
        Assert.Equal(2, reloaded.GetWorkingIntervals(monday).Count);
        Assert.Empty(reloaded.GetWorkingIntervals(monday.AddDays(7)));
    }
}
