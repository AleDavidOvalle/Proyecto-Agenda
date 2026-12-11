using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Availability;
using Agenda.Application.Panel;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agenda.IntegrationTests.Api;

/// <summary>El negocio cambia el estado de una cita desde el panel (D-20), con la API completa y SQL Server real.</summary>
public class PanelAppointmentStatusApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

    private readonly HttpClient _client = factory.CreateClient();

    /// <summary>
    /// Guarda una cita confirmada que empieza en <paramref name="hoursFromNow"/> horas (negativo: ya empezó), reservada
    /// tres días antes, sin mover el reloj de la API.
    /// </summary>
    private Task<Appointment> SeedAsync(double hoursFromNow)
    {
        var start = DateTime.UtcNow.AddHours(hoursFromNow);
        return SeedAtAsync(new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute / 15 * 15, 0, DateTimeKind.Utc));
    }

    private async Task<Appointment> SeedAtAsync(DateTime start)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(0, 0), new TimeOnly(23, 45));

        var appointment = Appointment.Book(employee, service, start,
            new Customer("Ana", $"{Guid.NewGuid():N}@correo.com", "300"), start.AddDays(-3));

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee, appointment);
        await db.SaveChangesAsync();
        return appointment;
    }

    private async Task<HttpResponseMessage> PostAsync(
        Guid id, string action, bool authenticated = true, string userName = "Ana")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/panel/appointments/{id}/{action}");
        if (authenticated)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync(userName));
        return await _client.SendAsync(request);
    }

    private async Task<Appointment> ReloadAsync(Guid id)
    {
        await using var db = factory.CreateDbContext();
        return await db.Appointments.SingleAsync(a => a.Id == id);
    }

    [Theory]
    [InlineData("attended")]
    [InlineData("no-show")]
    [InlineData("cancel")]
    public async Task WithoutToken_Returns401_AndNothingChanges(string action)
    {
        var appointment = await SeedAsync(hoursFromNow: -1);

        var response = await PostAsync(appointment.Id, action, authenticated: false);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(AppointmentStatus.Confirmed, (await ReloadAsync(appointment.Id)).Status);
    }

    [Theory]
    [InlineData("attended", AppointmentStatus.Attended)]
    [InlineData("no-show", AppointmentStatus.NoShow)]
    public async Task AfterTheStart_ChangesTheStatus(string action, AppointmentStatus expected)
    {
        var appointment = await SeedAsync(hoursFromNow: -1);

        var response = await PostAsync(appointment.Id, action);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(expected, (await ReloadAsync(appointment.Id)).Status);
    }

    [Theory]
    [InlineData("attended")]
    [InlineData("no-show")]
    public async Task BeforeTheStart_Returns400(string action)
    {
        var appointment = await SeedAsync(hoursFromNow: 3);

        var response = await PostAsync(appointment.Id, action);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("La cita todavía no ha empezado.", problem!.Title);
        Assert.Equal(AppointmentStatus.Confirmed, (await ReloadAsync(appointment.Id)).Status);
    }

    [Fact]
    public async Task Cancel_FreesTheSlot_AndQueuesAnEmailForTheCustomer()
    {
        // Una hora fija (en dos días, 10:00 en Bogotá), para que el turno quede dentro del horario a cualquier hora en
        // que corra la prueba.
        var appointment = await SeedAtAsync(DateTime.UtcNow.Date.AddDays(2).AddHours(15));

        var response = await PostAsync(appointment.Id, "cancel");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(AppointmentStatus.Cancelled, (await ReloadAsync(appointment.Id)).Status);

        // El turno vuelve a estar libre para otro cliente.
        var start = new DateTimeOffset(appointment.StartUtc, TimeSpan.Zero).ToOffset(BogotaOffset);
        var slots = await _client.GetFromJsonAsync<List<AvailableSlotDto>>(
            $"/api/availability?serviceId={appointment.ServiceId}&employeeId={appointment.EmployeeId}&date={start:yyyy-MM-dd}");
        Assert.Contains(slots!, s => s.Start == start);

        await using var db = factory.CreateDbContext();
        var email = await db.OutboxEmails.SingleAsync(e => e.To == appointment.Customer.Email);
        Assert.StartsWith("Tu cita fue cancelada: Corte", email.Subject);
    }

    [Fact]
    public async Task TheAgenda_ShowsWhoChangedTheStatusAndWhen()
    {
        // D-24: la reserva la hizo el cliente (sin usuario) y el cambio, la persona del panel que inició sesión.
        var appointment = await SeedAsync(hoursFromNow: -1);
        var before = DateTimeOffset.UtcNow;

        await PostAsync(appointment.Id, "no-show", userName: "Marta");

        var date = DateOnly.FromDateTime(new DateTimeOffset(appointment.StartUtc, TimeSpan.Zero).ToOffset(BogotaOffset).DateTime);
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/panel/agenda?date={date:yyyy-MM-dd}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        var day = await (await _client.SendAsync(request)).Content.ReadFromJsonAsync<PanelDayDto>();

        var history = day!.Appointments.Single(a => a.Id == appointment.Id).History;
        Assert.Equal(
            [("Confirmed", (string?)null), ("NoShow", "Marta")],
            history.Select(c => (c.Status, c.StaffUserName)));
        Assert.Equal(new DateTimeOffset(appointment.StartUtc.AddDays(-3), TimeSpan.Zero), history[0].At);
        Assert.Equal(BogotaOffset, history[1].At.Offset);
        Assert.InRange(history[1].At, before, DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task AFinalStatus_CannotChangeAgain()
    {
        var appointment = await SeedAsync(hoursFromNow: -1);
        await PostAsync(appointment.Id, "attended");

        var response = await PostAsync(appointment.Id, "cancel");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AppointmentStatus.Attended, (await ReloadAsync(appointment.Id)).Status);
    }

    [Fact]
    public async Task UnknownAppointment_Returns404()
    {
        var response = await PostAsync(Guid.NewGuid(), "cancel");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
