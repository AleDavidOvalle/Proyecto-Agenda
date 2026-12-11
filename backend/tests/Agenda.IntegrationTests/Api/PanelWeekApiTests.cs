using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Common;
using Agenda.Application.Panel;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;

namespace Agenda.IntegrationTests.Api;

/// <summary>La agenda de la semana en el panel (D-22), con la API completa y SQL Server real.</summary>
public class PanelWeekApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

    /// <summary>Un lunes a dos semanas de hoy: todas las citas de la prueba quedan en el futuro.</summary>
    private static readonly DateOnly Monday = BusinessCalendar.WeekStartOf(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(14)));
    private static readonly DateOnly Sunday = Monday.AddDays(6);

    private static DateTime Utc(DateOnly date, int hour, int minute = 0) =>
        new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, minute)), BogotaOffset).UtcDateTime;

    private async Task<HttpResponseMessage> GetWeekAsync(DateOnly date, bool signedIn = true)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/panel/agenda/week?date={date:yyyy-MM-dd}");
        if (signedIn)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());
        return await factory.CreateClient().SendAsync(request);
    }

    /// <summary>Un empleado que trabaja todos los días de 9:00 a 20:00 y la cita de cada hora pedida.</summary>
    private async Task<(Employee Employee, List<Appointment> Appointments)> SeedAsync(
        string name, Action<Employee>? configure = null, params DateTime[] appointmentsUtc)
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create(name);
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(20, 0));
        configure?.Invoke(employee);

        var appointments = appointmentsUtc
            .Select(start => Appointment.Book(employee, service, start,
                new Customer("Ana Pérez", $"{Guid.NewGuid():N}@correo.com", "300"), DateTime.UtcNow))
            .ToList();

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee);
        db.AddRange(appointments);
        await db.SaveChangesAsync();
        return (employee, appointments);
    }

    [Fact]
    public async Task Week_WithoutToken_ReturnsUnauthorized()
    {
        var response = await GetWeekAsync(Monday, signedIn: false);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Week_AnyDay_ReturnsMondayToSundayWithEachDaysHours()
    {
        var wednesday = Monday.AddDays(2);
        var (employee, _) = await SeedAsync("Laura", e =>
        {
            e.AddBreak(DayOfWeek.Tuesday, new TimeOnly(13, 0), new TimeOnly(14, 0));
            e.AddDayOff(wednesday);
        });

        var response = await GetWeekAsync(wednesday);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var week = await response.Content.ReadFromJsonAsync<PanelWeekDto>();
        Assert.Equal(Monday, week!.Start);
        Assert.Equal(Sunday, week.End);

        var laura = Assert.Single(week.Employees, e => e.Id == employee.Id);
        Assert.Equal(Enumerable.Range(0, 7).Select(Monday.AddDays), laura.Days.Select(d => d.Date));
        Assert.Equal([new TimeRangeDto(new TimeOnly(9, 0), new TimeOnly(20, 0))], laura.Days[0].WorkingIntervals);
        // El martes, sin el descanso; el miércoles es su día libre.
        Assert.Equal(
            [new TimeRangeDto(new TimeOnly(9, 0), new TimeOnly(13, 0)), new TimeRangeDto(new TimeOnly(14, 0), new TimeOnly(20, 0))],
            laura.Days[1].WorkingIntervals);
        Assert.Empty(laura.Days[2].WorkingIntervals);
    }

    [Fact]
    public async Task Week_ReturnsOnlyTheAppointmentsFromMondayToSundayInTheBusinessTimeZone()
    {
        // El domingo a las 19:30 de Bogotá ya es lunes en UTC, pero es de esta semana; el lunes siguiente, no.
        var (employee, appointments) = await SeedAsync("Carlos", appointmentsUtc:
        [
            Utc(Monday.AddDays(-1), 19, 30),
            Utc(Monday, 9),
            Utc(Sunday, 19, 30),
            Utc(Sunday.AddDays(1), 9),
        ]);

        var week = await (await GetWeekAsync(Sunday)).Content.ReadFromJsonAsync<PanelWeekDto>();

        var mine = week!.Appointments.Where(a => a.EmployeeId == employee.Id).ToList();
        Assert.Equal([appointments[1].Id, appointments[2].Id], mine.Select(a => a.Id));
        Assert.Equal(new DateTimeOffset(Sunday.ToDateTime(new TimeOnly(19, 30)), BogotaOffset), mine[1].Start);
        Assert.Equal("Carlos", mine[1].EmployeeName);
        Assert.Equal("Corte", mine[1].ServiceName);
    }

    [Fact]
    public async Task Week_KeepsADeactivatedEmployeeWithAppointmentsThatWeek_WithoutHours()
    {
        var (employee, appointments) = await SeedAsync("Marta", appointmentsUtc: [Utc(Monday.AddDays(4), 11)]);

        // Nada se borra: el empleado se desactiva, pero la cita que ya tenía sigue en su semana.
        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.Employees.FindAsync(employee.Id);
            stored!.Deactivate();
            await db.SaveChangesAsync();
        }

        var week = await (await GetWeekAsync(Monday)).Content.ReadFromJsonAsync<PanelWeekDto>();

        var marta = Assert.Single(week!.Employees, e => e.Id == employee.Id);
        Assert.All(marta.Days, d => Assert.Empty(d.WorkingIntervals));
        Assert.Contains(week.Appointments, a => a.Id == appointments[0].Id);
    }
}
