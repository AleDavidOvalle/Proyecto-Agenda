using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.IntegrationTests.Api;

/// <summary>
/// Los roles del panel (D-25): el personal usa la agenda y cambia el estado de las citas; la configuración del negocio
/// es solo del dueño. Con la API completa y SQL Server real.
/// </summary>
public class PanelRolesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, StaffRole role, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync(role: role));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await _client.SendAsync(request);
    }

    /// <summary>Todos los endpoints de la configuración, de lectura y de escritura.</summary>
    public static TheoryData<string, string> ConfigurationEndpoints()
    {
        var id = Guid.NewGuid();
        return new()
        {
            { "GET", "/api/panel/services" },
            { "POST", "/api/panel/services" },
            { "PUT", $"/api/panel/services/{id}" },
            { "POST", $"/api/panel/services/{id}/activate" },
            { "POST", $"/api/panel/services/{id}/deactivate" },
            { "GET", "/api/panel/employees" },
            { "POST", "/api/panel/employees" },
            { "PUT", $"/api/panel/employees/{id}" },
            { "POST", $"/api/panel/employees/{id}/activate" },
            { "POST", $"/api/panel/employees/{id}/deactivate" },
            { "GET", $"/api/panel/employees/{id}/schedule" },
            { "PUT", $"/api/panel/employees/{id}/schedule" },
            { "POST", $"/api/panel/employees/{id}/days-off/2027-01-04" },
            { "DELETE", $"/api/panel/employees/{id}/days-off/2027-01-04" },
            { "GET", "/api/panel/users" },
            { "POST", "/api/panel/users" },
            { "PUT", $"/api/panel/users/{id}" },
            { "PUT", $"/api/panel/users/{id}/password" },
            { "POST", $"/api/panel/users/{id}/activate" },
            { "POST", $"/api/panel/users/{id}/deactivate" },
        };
    }

    [Theory]
    [MemberData(nameof(ConfigurationEndpoints))]
    public async Task Staff_CannotTouchTheConfiguration_Returns403InSpanish(string method, string url)
    {
        // El 403 llega antes de leer el cuerpo o buscar el id: el rol se revisa primero.
        var response = await SendAsync(new HttpMethod(method), url, StaffRole.Staff, body: new { });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Tu usuario no tiene permiso para esto. Pídeselo al dueño del negocio.", problem!.Title);
    }

    [Fact]
    public async Task Staff_CannotCreateAService_AndNothingIsSaved()
    {
        var name = $"Servicio {Guid.NewGuid():N}";

        var response = await SendAsync(HttpMethod.Post, "/api/panel/services", StaffRole.Staff,
            new { name, durationMinutes = 30, price = 20_000m });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.False(await db.Services.AnyAsync(s => s.Name == name));
    }

    [Fact]
    public async Task Owner_CanUseTheConfiguration()
    {
        var response = await SendAsync(HttpMethod.Get, "/api/panel/services", StaffRole.Owner);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/panel/agenda?date=2027-01-04")]
    [InlineData("/api/panel/agenda/week?date=2027-01-04")]
    public async Task Staff_SeesTheAgenda(string url)
    {
        var response = await SendAsync(HttpMethod.Get, url, StaffRole.Staff);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Staff_ChangesTheStatusOfAnAppointment()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        var start = DateTime.UtcNow.Date.AddDays(2).AddHours(15);
        var appointment = Appointment.Book(employee, service, start,
            new Customer("Ana", $"{Guid.NewGuid():N}@correo.com", "300"), start.AddDays(-3));
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(service, employee, appointment);
            await db.SaveChangesAsync();
        }

        var response = await SendAsync(HttpMethod.Post, $"/api/panel/appointments/{appointment.Id}/cancel", StaffRole.Staff);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var check = factory.CreateDbContext();
        Assert.Equal(AppointmentStatus.Cancelled, (await check.Appointments.SingleAsync(a => a.Id == appointment.Id)).Status);
    }

    [Fact]
    public async Task Login_ReturnsTheRole_SoThePanelCanHideWhatTheUserCannotOpen()
    {
        const string password = "Secreta123!";
        var hasher = factory.Services.GetRequiredService<IPasswordHasher>();
        var user = StaffUser.Create($"{Guid.NewGuid():N}@barberia.com", "Sofía", hasher.Hash(password), StaffRole.Staff);
        await using (var db = factory.CreateDbContext())
        {
            db.Add(user);
            await db.SaveChangesAsync();
        }

        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(user.Email, password));

        Assert.Equal("Staff", (await response.Content.ReadFromJsonAsync<LoginResultDto>())!.Role);
    }
}
