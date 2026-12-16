using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Agenda.Application.Availability;
using Agenda.Application.Configuration;
using Agenda.Application.Panel;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.IntegrationTests.Api;

/// <summary>El horario semanal y los días libres de cada empleado desde el panel (D-21), con SQL Server real.</summary>
public class PanelScheduleApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);
    private static readonly TimeOnly Nine = new(9, 0), Six = new(18, 0);

    private readonly HttpClient _client = factory.CreateClient();

    /// <summary>El próximo <paramref name="day"/> que esté por lo menos a 2 días (lejos de la anticipación mínima).</summary>
    private static DateOnly Next(DayOfWeek day)
    {
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        while (date.DayOfWeek != day)
            date = date.AddDays(1);
        return date;
    }

    private static DateTime Utc(DateOnly date, TimeOnly localTime) =>
        new DateTimeOffset(date.ToDateTime(localTime), BogotaOffset).UtcDateTime;

    private async Task<HttpClient> PanelClientAsync()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        return client;
    }

    /// <summary>Un empleado que trabaja todos los días de 9:00 a 18:00, con una cita confirmada si se pide.</summary>
    private async Task<(Employee Employee, Service Service, Appointment? Appointment)> SeedAsync(DateTime? appointmentAtUtc = null)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, Nine, Six);
        var appointment = appointmentAtUtc is { } start
            ? Appointment.Book(employee, service, start, new Customer("Ana Pérez", $"{Guid.NewGuid():N}@correo.com", "300"), start.AddDays(-3))
            : null;

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee);
        if (appointment is not null)
            db.Add(appointment);
        await db.SaveChangesAsync();
        return (employee, service, appointment);
    }

    private static SaveScheduleCommand Week(params WorkingDayDto[] days) => new(days, Version: null);

    /// <summary>Guarda la semana como el panel: con la versión del horario que acaba de leer (D-27).</summary>
    private static async Task<HttpResponseMessage> SaveWeekAsync(HttpClient panel, Guid employeeId, SaveScheduleCommand week)
    {
        var url = $"/api/panel/employees/{employeeId}/schedule";
        var current = await panel.GetFromJsonAsync<EmployeeScheduleDto>(url);
        return await panel.PutAsJsonAsync(url, week with { Version = current!.Version });
    }

    private static WorkingDayDto Day(DayOfWeek day, int from, int to, params (int, int)[] breaks) =>
        new(day, new TimeOnly(from, 0), new TimeOnly(to, 0), breaks.Select(b => new TimeRangeDto(new TimeOnly(b.Item1, 0), new TimeOnly(b.Item2, 0))).ToList());

    private async Task<List<TimeOnly>> FreeStartsAsync(Service service, Employee employee, DateOnly date)
    {
        var slots = await _client.GetFromJsonAsync<List<AvailableSlotDto>>(
            $"/api/availability?serviceId={service.Id}&date={date:yyyy-MM-dd}&employeeId={employee.Id}");
        return slots!.Select(s => TimeOnly.FromDateTime(s.Start.DateTime)).ToList();
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await _client.GetAsync($"/api/panel/employees/{Guid.NewGuid()}/schedule");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Save_ReplacesTheWholeWeek_AndTheAvailabilityFollowsIt()
    {
        var panel = await PanelClientAsync();
        var (employee, service, _) = await SeedAsync();

        var response = await SaveWeekAsync(panel, employee.Id,
            Week(Day(DayOfWeek.Monday, 10, 13, (11, 12)), Day(DayOfWeek.Saturday, 8, 12)));

        response.EnsureSuccessStatusCode();
        var schedule = await panel.GetFromJsonAsync<EmployeeScheduleDto>($"/api/panel/employees/{employee.Id}/schedule");
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Saturday], schedule!.Days.Select(d => d.Day));
        Assert.Equal([new TimeRangeDto(new TimeOnly(11, 0), new TimeOnly(12, 0))], schedule.Days[0].Breaks);

        // Un servicio de 30 minutos, con turnos cada 15: de 10:00 a 11:00 y de 12:00 a 13:00, sin pisar el descanso.
        Assert.Equal(
            [new TimeOnly(10, 0), new TimeOnly(10, 15), new TimeOnly(10, 30), new TimeOnly(12, 0), new TimeOnly(12, 15), new TimeOnly(12, 30)],
            await FreeStartsAsync(service, employee, Next(DayOfWeek.Monday)));
        Assert.Empty(await FreeStartsAsync(service, employee, Next(DayOfWeek.Tuesday))); // Ya no trabaja los martes.
    }

    [Theory]
    [InlineData(9, 18, 17, 19, "El descanso debe quedar dentro del horario de ese día.")]
    [InlineData(18, 9, 12, 13, "La hora de inicio debe ser anterior a la hora de fin.")]
    public async Task Save_BreakingARule_Returns400_AndSavesNothing(int from, int to, int breakFrom, int breakTo, string message)
    {
        var panel = await PanelClientAsync();
        var (employee, _, _) = await SeedAsync();

        var response = await SaveWeekAsync(panel, employee.Id,
            Week(Day(DayOfWeek.Tuesday, 9, 18), Day(DayOfWeek.Monday, from, to, (breakFrom, breakTo))));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        var schedule = await panel.GetFromJsonAsync<EmployeeScheduleDto>($"/api/panel/employees/{employee.Id}/schedule");
        Assert.Equal(7, schedule!.Days.Count);
    }

    [Fact]
    public async Task Save_WithTheSameDayTwice_Returns400()
    {
        var panel = await PanelClientAsync();
        var (employee, _, _) = await SeedAsync();

        var response = await SaveWeekAsync(panel, employee.Id,
            Week(Day(DayOfWeek.Monday, 9, 12), Day(DayOfWeek.Monday, 14, 18)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Save_LeavingAConfirmedAppointmentOut_Returns409WithIt_AndSavesNothing()
    {
        var panel = await PanelClientAsync();
        var monday = Next(DayOfWeek.Monday);
        var (employee, _, appointment) = await SeedAsync(Utc(monday, new TimeOnly(15, 0)));

        // Los lunes solo hasta las 13:00: la cita de las 15:00 quedaría por fuera.
        var response = await SaveWeekAsync(panel, employee.Id,
            Week(Day(DayOfWeek.Monday, 9, 13), Day(DayOfWeek.Tuesday, 9, 18)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
        Assert.Equal("Con este horario, Laura tendría 1 cita confirmada por fuera. Cancélalas primero desde la agenda.", problem.Title);
        var listed = Assert.Single(((JsonElement)problem.Extensions["appointments"]!).EnumerateArray());
        Assert.Equal(appointment!.Id, listed.GetProperty("id").GetGuid());
        var schedule = await panel.GetFromJsonAsync<EmployeeScheduleDto>($"/api/panel/employees/{employee.Id}/schedule");
        Assert.Equal(7, schedule!.Days.Count);
    }

    [Fact]
    public async Task Save_KeepingTheAppointmentsInside_Works()
    {
        var panel = await PanelClientAsync();
        var monday = Next(DayOfWeek.Monday);
        var (employee, _, _) = await SeedAsync(Utc(monday, new TimeOnly(15, 0)));

        // Un descanso que no la pisa y otros días distintos: la cita sigue cabiendo.
        var response = await SaveWeekAsync(panel, employee.Id,
            Week(Day(DayOfWeek.Monday, 9, 18, (12, 13))));

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task DayOff_OnADayWithAnAppointment_Returns409_OnAFreeDay_ClosesIt_AndRemovingItReopensIt()
    {
        var panel = await PanelClientAsync();
        var monday = Next(DayOfWeek.Monday);
        var (employee, service, _) = await SeedAsync(Utc(monday, new TimeOnly(15, 0)));
        var tuesday = monday.AddDays(1);

        var busy = await panel.PostAsync($"/api/panel/employees/{employee.Id}/days-off/{monday:yyyy-MM-dd}", null);
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        Assert.Equal("Laura tiene 1 cita confirmada ese día. Cancélalas primero desde la agenda.",
            (await busy.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);

        (await panel.PostAsync($"/api/panel/employees/{employee.Id}/days-off/{tuesday:yyyy-MM-dd}", null)).EnsureSuccessStatusCode();
        Assert.Empty(await FreeStartsAsync(service, employee, tuesday));
        var schedule = await panel.GetFromJsonAsync<EmployeeScheduleDto>($"/api/panel/employees/{employee.Id}/schedule");
        Assert.Equal([tuesday], schedule!.DaysOff);

        (await panel.DeleteAsync($"/api/panel/employees/{employee.Id}/days-off/{tuesday:yyyy-MM-dd}")).EnsureSuccessStatusCode();
        Assert.NotEmpty(await FreeStartsAsync(service, employee, tuesday));
    }

    [Fact]
    public async Task DayOff_InThePast_Returns400()
    {
        var panel = await PanelClientAsync();
        var (employee, _, _) = await SeedAsync();
        var lastWeek = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-7));

        var response = await panel.PostAsync($"/api/panel/employees/{employee.Id}/days-off/{lastWeek:yyyy-MM-dd}", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("No se puede dar un día libre en una fecha que ya pasó.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task UnknownEmployee_Returns404()
    {
        var panel = await PanelClientAsync();

        var response = await panel.GetAsync($"/api/panel/employees/{Guid.NewGuid()}/schedule");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
