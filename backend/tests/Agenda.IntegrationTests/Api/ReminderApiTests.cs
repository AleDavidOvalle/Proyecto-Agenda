using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Web;
using Agenda.Application.Booking;
using Agenda.Application.Reminders;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.IntegrationTests.Api;

/// <summary>El recordatorio 24 horas antes (D-16), contra SQL Server real.</summary>
public partial class ReminderApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [GeneratedRegex(@"/cancelar\?cita=[0-9a-f-]+&codigo=(?<code>\S+)")]
    private static partial Regex CancelLink();

    private static string CodeIn(string body) => HttpUtility.UrlDecode(CancelLink().Match(body).Groups["code"].Value);

    /// <summary>
    /// Guarda una cita que empieza en <paramref name="hoursFromNow"/> horas, reservada hace tres días: así el
    /// recordatorio ya toca, sin tener que esperar ni mover el reloj de la API.
    /// </summary>
    private async Task<(Appointment Appointment, string ConfirmationCode)> SeedAsync(double hoursFromNow)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);

        var start = DateTime.UtcNow.AddHours(hoursFromNow);
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute / 15 * 15, 0, DateTimeKind.Utc);
        var bookedAt = start.AddDays(-3);
        var appointment = Appointment.Book(employee, service, start,
            new Customer("Ana", $"{Guid.NewGuid():N}@correo.com", "300"), bookedAt);
        var confirmationCode = appointment.IssueCancellationCode(bookedAt);

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee, appointment);
        await db.SaveChangesAsync();
        return (appointment, confirmationCode);
    }

    private async Task<int> QueueRemindersAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ReminderService>().QueueDueRemindersAsync(CancellationToken.None);
    }

    private async Task<List<string>> SubjectsSentToAsync(string email)
    {
        await using var db = factory.CreateDbContext();
        return await db.OutboxEmails.Where(e => e.To == email).Select(e => e.Subject).ToListAsync();
    }

    [Fact]
    public async Task Reminder_IsQueuedOnce_WithItsOwnLink_AndTheConfirmationLinkStillWorks()
    {
        var (appointment, confirmationCode) = await SeedAsync(hoursFromNow: 23);

        await QueueRemindersAsync();
        await QueueRemindersAsync(); // La segunda vuelta no lo repite.

        await using var db = factory.CreateDbContext();
        var reminder = await db.OutboxEmails.SingleAsync(e => e.To == appointment.Customer.Email);
        Assert.StartsWith("Recordatorio: tu cita es mañana", reminder.Subject);

        // Los dos links funcionan (D-16): el del recordatorio y el de la confirmación.
        var reminderCode = CodeIn(reminder.Body);
        Assert.NotEqual(confirmationCode, reminderCode);
        foreach (var code in new[] { reminderCode, confirmationCode })
        {
            var response = await _client.GetAsync($"/api/appointments/{appointment.Id}?code={Uri.EscapeDataString(code)}");
            response.EnsureSuccessStatusCode();
        }
    }

    [Fact]
    public async Task CancelledAppointment_GetsNoReminder()
    {
        var (appointment, code) = await SeedAsync(hoursFromNow: 23);
        var cancel = await _client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/cancel", new { code });
        cancel.EnsureSuccessStatusCode();

        await QueueRemindersAsync();

        Assert.DoesNotContain(await SubjectsSentToAsync(appointment.Customer.Email), s => s.StartsWith("Recordatorio"));
    }

    [Fact]
    public async Task AppointmentMoreThan24HoursAway_IsNotRemindedYet()
    {
        var (appointment, _) = await SeedAsync(hoursFromNow: 30);

        await QueueRemindersAsync();

        Assert.Empty(await SubjectsSentToAsync(appointment.Customer.Email));
    }

    [Fact]
    public async Task BookingLessThan24HoursAhead_GetsOnlyTheConfirmation()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(0, 0), new TimeOnly(23, 45));
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(service, employee);
            await db.SaveChangesAsync();
        }

        // Un turno dentro de unas 3 horas: con más de 1 hora de anticipación, pero menos de 24.
        var slots = await _client.GetFromJsonAsync<List<Agenda.Application.Availability.AvailableSlotDto>>(
            $"/api/availability?serviceId={service.Id}&date={DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-5).AddHours(3)):yyyy-MM-dd}&employeeId={employee.Id}");
        var soon = slots!.First(s => s.Start > DateTimeOffset.UtcNow.AddHours(2));
        var email = $"{Guid.NewGuid():N}@correo.com";
        var booking = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(service.Id, employee.Id, soon.Start, "Ana", email, "300"));
        booking.EnsureSuccessStatusCode();

        await QueueRemindersAsync();

        Assert.Equal(["Tu cita quedó reservada"], (await SubjectsSentToAsync(email)).Select(s => s.Split(':')[0]));
    }
}
