using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Booking;
using Agenda.Application.Catalog;
using Agenda.Application.Configuration;
using Agenda.Domain.Employees;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.IntegrationTests.Api;

/// <summary>El negocio administra sus servicios desde el panel (D-21), con la API completa y SQL Server real.</summary>
public class PanelServicesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

    private readonly HttpClient _client = factory.CreateClient();

    private async Task<HttpClient> PanelClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        return client;
    }

    private static string UniqueName(string name) => $"{name} {Guid.NewGuid():N}"[..30];

    private static async Task<AdminServiceDto> CreateAsync(HttpClient panel, string name, int minutes = 30, decimal price = 25_000m)
    {
        var response = await panel.PostAsJsonAsync("/api/panel/services", new SaveServiceCommand(name, minutes, price));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AdminServiceDto>())!;
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var list = await _client.GetAsync("/api/panel/services");
        var create = await _client.PostAsJsonAsync("/api/panel/services", new SaveServiceCommand("Corte", 30, 25_000m));

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task Create_ShowsUpOnThePublicPage()
    {
        var panel = await PanelClientAsync();
        var name = UniqueName("Cejas");

        var created = await CreateAsync(panel, name, minutes: 15, price: 10_000m);

        Assert.True(created.IsActive);
        var publicServices = await _client.GetFromJsonAsync<List<ServiceDto>>("/api/services");
        Assert.Contains(publicServices!, s => s.Id == created.Id && s.DurationMinutes == 15 && s.Price == 10_000m);
    }

    [Theory]
    [InlineData("", 30, 25_000, "El servicio necesita un nombre.")]
    [InlineData("Corte", 20, 25_000, "La duración debe ser de 15 minutos o un múltiplo de 15.")]
    [InlineData("Corte", 30, -1, "El precio no puede ser negativo.")]
    public async Task Create_WithInvalidData_Returns400WithTheRule(string name, int minutes, decimal price, string message)
    {
        var panel = await PanelClientAsync();

        var response = await panel.PostAsJsonAsync("/api/panel/services", new SaveServiceCommand(name, minutes, price));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Update_ChangesNameDurationAndPrice()
    {
        var panel = await PanelClientAsync();
        var created = await CreateAsync(panel, UniqueName("Corte"));
        var newName = UniqueName("Corte clásico");

        var response = await panel.PutAsJsonAsync($"/api/panel/services/{created.Id}", new SaveServiceCommand(newName, 45, 30_000m, created.Version));

        response.EnsureSuccessStatusCode();
        var all = await panel.GetFromJsonAsync<List<AdminServiceDto>>("/api/panel/services");
        Assert.Contains(all!, s => s.Id == created.Id && s.Name == newName && s.DurationMinutes == 45 && s.Price == 30_000m);
    }

    [Fact]
    public async Task Deactivate_HidesItFromThePublicPage_ButNotFromThePanel_AndItCannotBeBooked()
    {
        var panel = await PanelClientAsync();
        var created = await CreateAsync(panel, UniqueName("Tinte"));
        var employee = Employee.Create("Laura");
        employee.AssignService(created.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(18, 0));
        await using (var db = factory.CreateDbContext())
        {
            db.Add(employee);
            await db.SaveChangesAsync();
        }

        (await panel.PostAsync($"/api/panel/services/{created.Id}/deactivate", null)).EnsureSuccessStatusCode();

        var publicServices = await _client.GetFromJsonAsync<List<ServiceDto>>("/api/services");
        Assert.DoesNotContain(publicServices!, s => s.Id == created.Id);
        var all = await panel.GetFromJsonAsync<List<AdminServiceDto>>("/api/panel/services");
        Assert.Contains(all!, s => s.Id == created.Id && !s.IsActive);

        // Aunque alguien tenga la página abierta con el servicio todavía en la lista, la reserva se rechaza.
        var start = new DateTimeOffset(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3)).ToDateTime(new TimeOnly(10, 0)), BogotaOffset);
        var booking = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(created.Id, employee.Id, start, "Ana", "ana@correo.com", "300"));
        Assert.Equal(HttpStatusCode.BadRequest, booking.StatusCode);
        Assert.Equal("Este servicio ya no está disponible.", (await booking.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        (await panel.PostAsync($"/api/panel/services/{created.Id}/activate", null)).EnsureSuccessStatusCode();
        publicServices = await _client.GetFromJsonAsync<List<ServiceDto>>("/api/services");
        Assert.Contains(publicServices!, s => s.Id == created.Id);
    }

    [Fact]
    public async Task UnknownService_Returns404()
    {
        var panel = await PanelClientAsync();

        var response = await panel.PutAsJsonAsync($"/api/panel/services/{Guid.NewGuid()}", new SaveServiceCommand("Corte", 30, 1m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
