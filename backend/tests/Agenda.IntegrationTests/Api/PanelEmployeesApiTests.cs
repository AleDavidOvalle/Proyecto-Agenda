using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Agenda.Application.Booking;
using Agenda.Application.Catalog;
using Agenda.Application.Configuration;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.IntegrationTests.Api;

/// <summary>El negocio administra sus empleados desde el panel (D-21), con la API completa y SQL Server real.</summary>
public class PanelEmployeesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

    private readonly HttpClient _client = factory.CreateClient();

    private async Task<HttpClient> PanelClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        return client;
    }

    private async Task<Service> SeedServiceAsync()
    {
        var service = Service.Create($"Corte {Guid.NewGuid():N}"[..20], TimeSpan.FromMinutes(30), 25_000m);
        await using var db = factory.CreateDbContext();
        db.Add(service);
        await db.SaveChangesAsync();
        return service;
    }

    /// <summary>Un empleado que atiende todos los días, con una cita confirmada en <paramref name="appointmentAt"/>.</summary>
    private async Task<(Employee Employee, Service Service, Appointment? Appointment)> SeedEmployeeAsync(DateTime? appointmentAt = null)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(0, 0), new TimeOnly(23, 45));
        var appointment = appointmentAt is { } start
            ? Appointment.Book(employee, service, start, new Customer("Ana Pérez", $"{Guid.NewGuid():N}@correo.com", "300"), start.AddDays(-3))
            : null;

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee);
        if (appointment is not null)
            db.Add(appointment);
        await db.SaveChangesAsync();
        return (employee, service, appointment);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var list = await _client.GetAsync("/api/panel/employees");
        var deactivate = await _client.PostAsync($"/api/panel/employees/{Guid.NewGuid()}/deactivate", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deactivate.StatusCode);
    }

    [Fact]
    public async Task Create_WithServices_OffersThemOnThePublicPage()
    {
        var panel = await PanelClientAsync();
        var service = await SeedServiceAsync();

        var response = await panel.PostAsJsonAsync("/api/panel/employees", new SaveEmployeeCommand("  Sofía  ", [service.Id]));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<AdminEmployeeDto>())!;
        Assert.Equal("Sofía", created.Name);
        Assert.True(created.IsActive);
        var offering = await _client.GetFromJsonAsync<List<EmployeeDto>>($"/api/services/{service.Id}/employees");
        Assert.Contains(offering!, e => e.Id == created.Id);
    }

    [Fact]
    public async Task Create_WithoutNameOrWithAnUnknownService_Returns400WithTheRule()
    {
        var panel = await PanelClientAsync();

        var noName = await panel.PostAsJsonAsync("/api/panel/employees", new SaveEmployeeCommand(" ", []));
        var unknown = await panel.PostAsJsonAsync("/api/panel/employees", new SaveEmployeeCommand("Sofía", [Guid.NewGuid()]));

        Assert.Equal(HttpStatusCode.BadRequest, noName.StatusCode);
        Assert.Equal("El empleado necesita un nombre.", (await noName.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal("Uno de los servicios elegidos no existe.", (await unknown.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Update_RenamesAndLeavesExactlyTheChosenServices()
    {
        var panel = await PanelClientAsync();
        var (employee, oldService, _) = await SeedEmployeeAsync();
        var newService = await SeedServiceAsync();
        var read = (await panel.GetFromJsonAsync<List<AdminEmployeeDto>>("/api/panel/employees"))!.Single(e => e.Id == employee.Id);

        var response = await panel.PutAsJsonAsync($"/api/panel/employees/{employee.Id}",
            new SaveEmployeeCommand("Laura Gómez", [newService.Id], read.Version));

        response.EnsureSuccessStatusCode();
        var all = await panel.GetFromJsonAsync<List<AdminEmployeeDto>>("/api/panel/employees");
        var saved = Assert.Single(all!, e => e.Id == employee.Id);
        Assert.Equal("Laura Gómez", saved.Name);
        Assert.Equal([newService.Id], saved.ServiceIds);
        var offeringOld = await _client.GetFromJsonAsync<List<EmployeeDto>>($"/api/services/{oldService.Id}/employees");
        Assert.DoesNotContain(offeringOld!, e => e.Id == employee.Id);
    }

    [Fact]
    public async Task Deactivate_WithConfirmedAppointmentsAhead_Returns409WithThemAndKeepsTheEmployee()
    {
        var panel = await PanelClientAsync();
        var start = DateTime.UtcNow.Date.AddDays(2).AddHours(15);
        var (employee, _, appointment) = await SeedEmployeeAsync(start);

        var response = await panel.PostAsync($"/api/panel/employees/{employee.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("Laura tiene 1 cita confirmada por delante. Cancélalas primero desde la agenda.", problem.Title);
        var listed = Assert.Single(((JsonElement)problem.Extensions["appointments"]!).EnumerateArray());
        Assert.Equal(appointment!.Id, listed.GetProperty("id").GetGuid());
        Assert.Equal("Ana Pérez", listed.GetProperty("customerName").GetString());
        Assert.Equal(new DateTimeOffset(start).ToOffset(BogotaOffset), listed.GetProperty("start").GetDateTimeOffset());

        var all = await panel.GetFromJsonAsync<List<AdminEmployeeDto>>("/api/panel/employees");
        Assert.True(all!.Single(e => e.Id == employee.Id).IsActive);
    }

    [Fact]
    public async Task Deactivate_AfterCancellingTheAppointments_Works_AndTheEmployeeCannotBeChosen()
    {
        var panel = await PanelClientAsync();
        var (employee, service, appointment) = await SeedEmployeeAsync(DateTime.UtcNow.Date.AddDays(2).AddHours(15));
        (await panel.PostAsync($"/api/panel/appointments/{appointment!.Id}/cancel", null)).EnsureSuccessStatusCode();

        (await panel.PostAsync($"/api/panel/employees/{employee.Id}/deactivate", null)).EnsureSuccessStatusCode();

        var offering = await _client.GetFromJsonAsync<List<EmployeeDto>>($"/api/services/{service.Id}/employees");
        Assert.DoesNotContain(offering!, e => e.Id == employee.Id);

        // Con la página abierta todavía se puede elegir: la API da el motivo real (400), no "ese turno ya no está libre".
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));
        var availability = await _client.GetAsync($"/api/availability?serviceId={service.Id}&date={day:yyyy-MM-dd}&employeeId={employee.Id}");
        var booking = await _client.PostAsJsonAsync("/api/appointments", new BookAppointmentCommand(
            service.Id, employee.Id, new DateTimeOffset(day.ToDateTime(new TimeOnly(10, 0)), BogotaOffset), "Beto", "beto@correo.com", "300"));
        foreach (var response in new[] { availability, booking })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("Este empleado ya no atiende citas. Elige otro.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        }

        (await panel.PostAsync($"/api/panel/employees/{employee.Id}/activate", null)).EnsureSuccessStatusCode();
        offering = await _client.GetFromJsonAsync<List<EmployeeDto>>($"/api/services/{service.Id}/employees");
        Assert.Contains(offering!, e => e.Id == employee.Id);
    }

    [Fact]
    public async Task Deactivate_OnlyPastAppointments_DoNotBlockIt()
    {
        var panel = await PanelClientAsync();
        var (employee, _, _) = await SeedEmployeeAsync(DateTime.UtcNow.Date.AddDays(-2).AddHours(15));

        var response = await panel.PostAsync($"/api/panel/employees/{employee.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnknownEmployee_Returns404()
    {
        var panel = await PanelClientAsync();

        var response = await panel.PostAsync($"/api/panel/employees/{Guid.NewGuid()}/activate", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
