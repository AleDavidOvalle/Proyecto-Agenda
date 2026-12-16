using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Common;
using Agenda.Application.Configuration;
using Agenda.Domain.Employees;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agenda.IntegrationTests.Api;

/// <summary>
/// Dos personas editan lo mismo de la configuración (D-27): las dos abrieron el formulario con la misma versión, la
/// primera guarda y la segunda recibe 409 en vez de borrar sin saberlo el cambio de la primera.
/// </summary>
public class ConfigurationConcurrencyApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<HttpClient> PanelClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        return client;
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ConcurrencyConflictException.ConfigurationChanged,
            (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    private async Task<Employee> SeedEmployeeAsync()
    {
        var employee = Employee.Create("Laura");
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(18, 0));
        await using var db = factory.CreateDbContext();
        db.Add(employee);
        await db.SaveChangesAsync();
        return employee;
    }

    [Fact]
    public async Task Service_TheSecondEditFromAnOldVersion_Returns409_AndTheFirstOneStays()
    {
        var ana = await PanelClientAsync();
        var marta = await PanelClientAsync();
        var created = await (await ana.PostAsJsonAsync("/api/panel/services",
            new SaveServiceCommand($"Corte {Guid.NewGuid():N}", 30, 25_000m))).Content.ReadFromJsonAsync<AdminServiceDto>();

        // Las dos abrieron el diálogo con la misma versión.
        var first = await ana.PutAsJsonAsync($"/api/panel/services/{created!.Id}",
            new SaveServiceCommand(created.Name, 30, 28_000m, created.Version));
        var second = await marta.PutAsJsonAsync($"/api/panel/services/{created.Id}",
            new SaveServiceCommand(created.Name, 45, 25_000m, created.Version));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.NotEqual(created.Version, (await first.Content.ReadFromJsonAsync<AdminServiceDto>())!.Version);
        await AssertConflictAsync(second);
        await using var db = factory.CreateDbContext();
        var stored = await db.Services.SingleAsync(s => s.Id == created.Id);
        Assert.Equal((28_000m, TimeSpan.FromMinutes(30)), (stored.Price, stored.Duration));
    }

    [Fact]
    public async Task Employee_TheSecondEditFromAnOldVersion_Returns409()
    {
        var panel = await PanelClientAsync();
        var employee = await SeedEmployeeAsync();
        var read = (await panel.GetFromJsonAsync<List<AdminEmployeeDto>>("/api/panel/employees"))!.Single(e => e.Id == employee.Id);

        var first = await panel.PutAsJsonAsync($"/api/panel/employees/{employee.Id}", new SaveEmployeeCommand("Laura Gómez", [], read.Version));
        var second = await panel.PutAsJsonAsync($"/api/panel/employees/{employee.Id}", new SaveEmployeeCommand("Laura G.", [], read.Version));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertConflictAsync(second);
    }

    [Fact]
    public async Task Schedule_ADayOffChangesTheVersion_SoTheWeekIsSavedWithTheNewOne()
    {
        // El horario y los días libres están en la fila del empleado: agregar un día libre también cambia la versión.
        // La página del horario recarga después de agregarlo y guarda la semana con la versión nueva.
        var panel = await PanelClientAsync();
        var employee = await SeedEmployeeAsync();
        var url = $"/api/panel/employees/{employee.Id}/schedule";
        var before = await panel.GetFromJsonAsync<EmployeeScheduleDto>(url);

        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var dayOff = await panel.PostAsync($"/api/panel/employees/{employee.Id}/days-off/{date:yyyy-MM-dd}", null);
        var after = await dayOff.Content.ReadFromJsonAsync<EmployeeScheduleDto>();
        var week = before!.Days.Take(5).ToList();

        Assert.NotEqual(before.Version, after!.Version);
        await AssertConflictAsync(await panel.PutAsJsonAsync(url, new SaveScheduleCommand(week, before.Version)));
        Assert.Equal(HttpStatusCode.OK, (await panel.PutAsJsonAsync(url, new SaveScheduleCommand(week, after.Version))).StatusCode);
    }

    [Fact]
    public async Task User_TheSecondEditFromAnOldVersion_Returns409()
    {
        var (other, _) = await factory.CreatePanelUserAndLoginAsync("Marta", StaffRole.Staff);
        var panel = await PanelClientAsync();
        var read = (await panel.GetFromJsonAsync<List<AdminUserDto>>("/api/panel/users"))!.Single(u => u.Id == other.Id);

        var first = await panel.PutAsJsonAsync($"/api/panel/users/{other.Id}", new UpdateUserCommand("Marta Ruiz", other.Email, "Staff", read.Version));
        var second = await panel.PutAsJsonAsync($"/api/panel/users/{other.Id}", new UpdateUserCommand("Marta", other.Email, "Owner", read.Version));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        await AssertConflictAsync(second);
        await using var db = factory.CreateDbContext();
        Assert.Equal(StaffRole.Staff, (await db.StaffUsers.SingleAsync(u => u.Id == other.Id)).Role);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.BadRequest)]
    [InlineData("no-es-base64!", HttpStatusCode.Conflict)]
    [InlineData("AAAAAAAAAAE=", HttpStatusCode.Conflict)] // Una versión bien formada, pero que no es la de la fila.
    public async Task AnEditWithoutTheVersionItRead_IsRejected(string? version, HttpStatusCode expected)
    {
        var panel = await PanelClientAsync();
        var created = await (await panel.PostAsJsonAsync("/api/panel/services",
            new SaveServiceCommand($"Barba {Guid.NewGuid():N}", 15, 15_000m))).Content.ReadFromJsonAsync<AdminServiceDto>();

        var response = await panel.PutAsJsonAsync($"/api/panel/services/{created!.Id}",
            new SaveServiceCommand(created.Name, 15, 1m, version));

        Assert.Equal(expected, response.StatusCode);
        await using var db = factory.CreateDbContext();
        Assert.Equal(15_000m, (await db.Services.SingleAsync(s => s.Id == created.Id)).Price);
    }
}
