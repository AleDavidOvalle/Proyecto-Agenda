using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Booking;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Agenda.IntegrationTests.Api;

/// <summary>El hub de SignalR del panel (D-13): quién puede conectarse y qué aviso llega al reservar.</summary>
public class RealtimeApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

    private readonly HttpClient _client = factory.CreateClient();

    /// <summary>El primer paso de toda conexión de SignalR: si aquí responde 401, el panel no se puede conectar.</summary>
    private Task<HttpResponseMessage> NegotiateAsync(string query = "", string? bearer = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/hubs/agenda/negotiate?negotiateVersion=1{query}");
        if (bearer is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        return _client.SendAsync(request);
    }

    private HubConnection CreateConnection(string token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/agenda"), options =>
            {
                // La API de prueba vive en memoria (TestServer): no hay red, así que se le pasa su propio handler.
                // TestServer no soporta WebSockets por esta vía; long polling usa el mismo hub y la misma autenticación.
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    [Fact]
    public async Task Hub_WithoutToken_ReturnsUnauthorized()
    {
        var response = await NegotiateAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Hub_AcceptsTheTokenInTheQueryString_LikeABrowserWebSocket()
    {
        var token = await factory.LoginAsNewPanelUserAsync();

        var response = await NegotiateAsync($"&access_token={token}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RestOfTheApi_DoesNotAcceptTheTokenInTheQueryString()
    {
        // Un token en la URL puede quedar en el historial o en los logs: fuera de /hubs solo vale el encabezado.
        var token = await factory.LoginAsNewPanelUserAsync();

        var response = await _client.GetAsync($"/api/panel/appointments?date={Day:yyyy-MM-dd}&access_token={token}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Booking_NotifiesTheConnectedPanelWhichDayChanged()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(service, employee);
            await db.SaveChangesAsync();
        }

        await using var connection = CreateConnection(await factory.LoginAsNewPanelUserAsync());
        var changedDay = new TaskCompletionSource<DateOnly>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<DateOnly>("AgendaChanged", date => changedDay.TrySetResult(date));
        await connection.StartAsync();

        var start = new DateTimeOffset(Day.ToDateTime(new TimeOnly(10, 0)), BogotaOffset);
        var booking = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(service.Id, employee.Id, start, "Ana Pérez", "ana@correo.com", "3001234567"));

        Assert.Equal(HttpStatusCode.Created, booking.StatusCode);
        Assert.Equal(Day, await changedDay.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
