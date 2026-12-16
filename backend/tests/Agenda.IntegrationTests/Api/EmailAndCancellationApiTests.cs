using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Web;
using Agenda.Application.Availability;
using Agenda.Application.Booking;
using Agenda.Domain.Appointments;
using Agenda.Domain.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Infrastructure.Email;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.IntegrationTests.Api;

/// <summary>El correo de confirmación por la bandeja de salida (D-14) y la cancelación con el link (D-15).</summary>
public partial class EmailAndCancellationApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

    private readonly HttpClient _client = factory.CreateClient();

    private static DateTimeOffset At(int hour) => new(Day.ToDateTime(new TimeOnly(hour, 0)), BogotaOffset);

    [GeneratedRegex(@"/cancelar\?cita=(?<id>[0-9a-f-]+)&codigo=(?<code>\S+)")]
    private static partial Regex CancelLink();

    private async Task<(Service Service, Employee Employee)> SeedAsync()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee);
        await db.SaveChangesAsync();
        return (service, employee);
    }

    /// <summary>Reserva con un correo único y devuelve el correo que quedó en la bandeja de salida.</summary>
    private async Task<(AppointmentDto Appointment, OutboxEmail Email)> BookAsync(Service service, Employee employee, int hour)
    {
        var customerEmail = $"{Guid.NewGuid():N}@correo.com";
        var response = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(service.Id, employee.Id, At(hour), "Ana Pérez", customerEmail, "3001234567"));
        response.EnsureSuccessStatusCode();

        await using var db = factory.CreateDbContext();
        var email = await db.OutboxEmails.SingleAsync(e => e.To == customerEmail);
        return ((await response.Content.ReadFromJsonAsync<AppointmentDto>())!, email);
    }

    private static (Guid Id, string Code) ReadCancelLink(string body)
    {
        var match = CancelLink().Match(body);
        Assert.True(match.Success, "El correo no trae el link para cancelar.");
        return (Guid.Parse(match.Groups["id"].Value), HttpUtility.UrlDecode(match.Groups["code"].Value));
    }

    [Fact]
    public async Task Booking_QueuesTheConfirmationEmail_WithTheCancelLink()
    {
        var (service, employee) = await SeedAsync();

        var (appointment, email) = await BookAsync(service, employee, 10);

        Assert.Null(email.SentUtc); // Todavía no se envió: está en la bandeja de salida.
        Assert.Contains("Tu cita quedó reservada", email.Subject);
        Assert.Contains("a las 10:00 a. m.", email.Body);
        Assert.Contains("Te atiende: Laura", email.Body);
        Assert.Equal(appointment.Id, ReadCancelLink(email.Body).Id);
    }

    [Fact]
    public async Task OutboxProcessor_SendsPendingEmailsOnce()
    {
        var (service, employee) = await SeedAsync();
        var (_, email) = await BookAsync(service, employee, 10);

        await ProcessOutboxAsync();
        await ProcessOutboxAsync(); // Una segunda vuelta no lo vuelve a enviar.

        Assert.Single(factory.Emails.Sent, m => m.To == email.To);
        await using var db = factory.CreateDbContext();
        var stored = await db.OutboxEmails.SingleAsync(e => e.Id == email.Id);
        Assert.NotNull(stored.SentUtc);

        // D-29: el cliente recibe el link completo, pero en la base ya no queda el código.
        var code = ReadCancelLink(email.Body).Code;
        Assert.Contains(code, factory.Emails.Sent.Single(m => m.To == email.To).Body);
        Assert.DoesNotContain(code, stored.Body);
        Assert.Contains("codigo=(oculto)", stored.Body);
    }

    [Fact]
    public async Task OutboxProcessor_WhenSendingFails_KeepsTheEmailAndRetriesLater()
    {
        var (service, employee) = await SeedAsync();
        var (_, email) = await BookAsync(service, employee, 11);

        factory.Emails.Fail = true;
        try
        {
            await ProcessOutboxAsync();
        }
        finally
        {
            factory.Emails.Fail = false;
        }

        await using var db = factory.CreateDbContext();
        var stored = await db.OutboxEmails.SingleAsync(e => e.Id == email.Id);
        Assert.Null(stored.SentUtc);
        Assert.Equal(1, stored.Attempts);
        Assert.Equal("El servidor de correo no responde.", stored.LastError);
        Assert.True(stored.NextAttemptUtc > DateTime.UtcNow); // No se reintenta enseguida.
    }

    [Fact]
    public async Task CancelWithTheLink_CancelsAndFreesTheSlot()
    {
        var (service, employee) = await SeedAsync();
        var (_, email) = await BookAsync(service, employee, 10);
        var (id, code) = ReadCancelLink(email.Body);

        var details = await _client.GetFromJsonAsync<AppointmentDto>($"/api/appointments/{id}?code={Uri.EscapeDataString(code)}");
        var cancel = await _client.PostAsJsonAsync($"/api/appointments/{id}/cancel", new { code });

        Assert.Equal("Confirmed", details!.Status);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        Assert.Equal("Cancelled", (await cancel.Content.ReadFromJsonAsync<AppointmentDto>())!.Status);

        // El turno vuelve a estar libre (D-07) y el cliente recibe el aviso de la cancelación.
        var slots = await _client.GetFromJsonAsync<List<AvailableSlotDto>>(
            $"/api/availability?serviceId={service.Id}&date={Day:yyyy-MM-dd}&employeeId={employee.Id}");
        Assert.Contains(slots!, s => s.Start == At(10));
        await using var db = factory.CreateDbContext();
        Assert.True(await db.OutboxEmails.AnyAsync(e => e.To == email.To && e.Subject.StartsWith("Cancelaste tu cita")));
    }

    [Fact]
    public async Task CancelWithAWrongCode_ReturnsNotFound_AndDoesNotCancel()
    {
        var (service, employee) = await SeedAsync();
        var (appointment, _) = await BookAsync(service, employee, 10);

        var response = await _client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/cancel",
            new { code = LinkCode.Generate() });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("El link para cancelar no es válido.", problem!.Title);
        await using var db = factory.CreateDbContext();
        Assert.Equal(AppointmentStatus.Confirmed, (await db.Appointments.SingleAsync(a => a.Id == appointment.Id)).Status);
    }

    [Fact]
    public async Task CancelLessThanTwoHoursBefore_ReturnsBadRequest()
    {
        // Una cita que empieza en una hora y media. Por la API no se puede reservar así de cerca del horario de
        // prueba, así que se guarda directo, con un "ahora" de hace tres horas.
        var (service, employee) = await SeedAsync();
        var start = DateTime.UtcNow.AddMinutes(90);
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute / 15 * 15, 0, DateTimeKind.Utc);
        var appointment = Appointment.Book(employee, service, start,
            new Customer("Ana", "ana@correo.com", "300"), nowUtc: start.AddHours(-3));
        var code = appointment.IssueCancellationCode(DateTime.UtcNow);
        await using (var db = factory.CreateDbContext())
        {
            db.Add(appointment);
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync($"/api/appointments/{appointment.Id}/cancel", new { code });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Solo puedes cancelar hasta 2 horas antes de la cita.", problem!.Title);
    }

    private async Task ProcessOutboxAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync(CancellationToken.None);
    }
}
