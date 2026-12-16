using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Application.Booking;
using Agenda.Application.Panel;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Agenda.IntegrationTests.Api;

/// <summary>El login del panel y la protección de /api/panel, con la API completa y SQL Server real.</summary>
public class PanelAuthApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Secreta123!";

    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

    private readonly HttpClient _client = factory.CreateClient();

    /// <summary>Crea un usuario con un correo único, para que las pruebas no choquen entre sí.</summary>
    private async Task<StaffUser> SeedUserAsync(bool active = true)
    {
        var hasher = factory.Services.GetRequiredService<IPasswordHasher>();
        var user = StaffUser.Create($"{Guid.NewGuid():N}@barberia.com", "Ana", hasher.Hash(Password), StaffRole.Owner);
        if (!active)
            user.Deactivate();

        await using var db = factory.CreateDbContext();
        db.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));

    private async Task<string> LoginAndGetTokenAsync()
    {
        var user = await SeedUserAsync();
        var response = await LoginAsync(user.Email, Password);
        var result = await response.Content.ReadFromJsonAsync<LoginResultDto>();
        return result!.AccessToken;
    }

    private Task<HttpResponseMessage> GetDayAsync(string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/panel/agenda?date={Day:yyyy-MM-dd}");
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    /// <summary>Un token con el mismo formato que los de la API, pero firmado con la clave que se indique.</summary>
    private static string ForgeToken(string signingKey, DateTime expiresUtc) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "Agenda.Api",
            Audience = "Agenda.Panel",
            IssuedAt = expiresUtc.AddHours(-8),
            NotBefore = expiresUtc.AddHours(-8),
            Expires = expiresUtc,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString())]),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        });

    [Fact]
    public async Task Login_ValidCredentials_ReturnsATokenThatLastsEightHours()
    {
        var user = await SeedUserAsync();

        var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<LoginResultDto>();
        Assert.False(string.IsNullOrEmpty(result!.AccessToken));
        Assert.InRange(result.ExpiresAt - DateTimeOffset.UtcNow, TimeSpan.FromHours(7.9), TimeSpan.FromHours(8));
    }

    [Fact]
    public async Task Login_WrongPassword_ReturnsUnauthorizedWithTheMessageInSpanish()
    {
        var user = await SeedUserAsync();

        var response = await LoginAsync(user.Email, "otra-contraseña");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Correo o contraseña incorrectos.", problem!.Title);
    }

    [Fact]
    public async Task Login_DeactivatedUser_ReturnsUnauthorized()
    {
        var user = await SeedUserAsync(active: false);

        var response = await LoginAsync(user.Email, Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ManyWrongPasswordsAtOnce_ChecksOnlyFive_AndBlocksTheRest()
    {
        var user = await SeedUserAsync();

        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => LoginAsync(user.Email, $"intento-{i}")));

        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
        Assert.Equal(15, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));

        var blocked = await LoginAsync(user.Email, Password); // La correcta tampoco pasa.
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.InRange(blocked.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(13), TimeSpan.FromMinutes(15));
        Assert.StartsWith("Demasiados intentos fallidos.", (await blocked.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task Login_WritingTheEmailInAnotherWay_DoesNotSkipTheLimit()
    {
        // SQL Server toma por iguales la "a" normal y la de ancho completo ("ａ"); el texto, en cambio, es distinto.
        var user = await SeedUserAsync();
        var lookalike = user.Email.Replace("@barberia", "@ｂarberia");
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(lookalike, Password)).StatusCode);
        for (var i = 0; i < 5; i++)
            await LoginAsync(user.Email, "equivocada");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(lookalike, Password)).StatusCode);
    }

    [Fact]
    public void PasswordHasher_WithoutAHash_NeverMatches()
    {
        var hasher = factory.Services.GetRequiredService<IPasswordHasher>();

        Assert.False(hasher.Verify(null, Password));
        Assert.True(hasher.Verify(hasher.Hash(Password), Password));
    }

    [Fact]
    public async Task Panel_WithoutToken_ReturnsUnauthorizedAsProblemDetails()
    {
        var response = await GetDayAsync(token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Necesitas iniciar sesión.", problem!.Title);
    }

    [Fact]
    public async Task Panel_TokenSignedWithAnotherKey_ReturnsUnauthorized()
    {
        // Alguien arma su propio token con los mismos datos, pero no conoce la clave de la API.
        var forged = ForgeToken("una-clave-que-la-api-no-conoce-0123456789", DateTime.UtcNow.AddHours(1));

        var response = await GetDayAsync(forged);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Panel_ExpiredToken_ReturnsUnauthorized()
    {
        // Firmado con la clave correcta, pero venció hace 2 minutos (más que el minuto de tolerancia).
        var expired = ForgeToken(ApiFactory.JwtSigningKey, DateTime.UtcNow.AddMinutes(-2));

        var response = await GetDayAsync(expired);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Panel_WithToken_ReturnsTheDayWithEmployeeHoursAndAppointments()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
        {
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
            employee.AddBreak(day, new TimeOnly(10, 30), new TimeOnly(10, 45));
        }

        var onDayOff = Employee.Create("Pedro");
        foreach (var day in Enum.GetValues<DayOfWeek>())
            onDayOff.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
        onDayOff.AddDayOff(Day);
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(service, employee, onDayOff);
            await db.SaveChangesAsync();
        }

        var start = new DateTimeOffset(Day.ToDateTime(new TimeOnly(10, 0)), BogotaOffset);
        var booking = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(service.Id, employee.Id, start, "Ana Pérez", "ana@correo.com", "3001234567"));
        var booked = await booking.Content.ReadFromJsonAsync<AppointmentDto>();

        var response = await GetDayAsync(await LoginAndGetTokenAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var agenda = await response.Content.ReadFromJsonAsync<PanelDayDto>();
        Assert.Equal(Day, agenda!.Date);

        // Cada empleado trae su horario de ese día, ya sin el descanso; quien tiene el día libre, sin horario.
        var laura = Assert.Single(agenda.Employees, e => e.Id == employee.Id);
        Assert.Equal(
            [new TimeRangeDto(new TimeOnly(9, 0), new TimeOnly(10, 30)), new TimeRangeDto(new TimeOnly(10, 45), new TimeOnly(12, 0))],
            laura.WorkingIntervals);
        Assert.Empty(Assert.Single(agenda.Employees, e => e.Id == onDayOff.Id).WorkingIntervals);

        var appointment = Assert.Single(agenda.Appointments, a => a.Id == booked!.Id);
        Assert.Equal(start, appointment.Start);
        Assert.Equal("Corte", appointment.ServiceName);
        Assert.Equal("Laura", appointment.EmployeeName);
        Assert.Equal("ana@correo.com", appointment.CustomerEmail);
        Assert.Equal("Confirmed", appointment.Status);
    }

    [Fact]
    public async Task Panel_KeepsAColumnForADeactivatedEmployeeWithAppointmentsThatDay()
    {
        var service = Service.Create("Barba", TimeSpan.FromMinutes(15), 15_000m);
        var employee = Employee.Create("Marta");
        employee.AssignService(service.Id);
        foreach (var day in Enum.GetValues<DayOfWeek>())
            employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
        await using (var db = factory.CreateDbContext())
        {
            db.AddRange(service, employee);
            await db.SaveChangesAsync();
        }

        var start = new DateTimeOffset(Day.ToDateTime(new TimeOnly(11, 0)), BogotaOffset);
        var booking = await _client.PostAsJsonAsync("/api/appointments",
            new BookAppointmentCommand(service.Id, employee.Id, start, "Luis", "luis@correo.com", "3001234567"));
        var booked = await booking.Content.ReadFromJsonAsync<AppointmentDto>();

        // Nada se borra: el empleado se desactiva, pero la cita que ya tenía sigue ahí.
        await using (var db = factory.CreateDbContext())
        {
            var stored = await db.Employees.FindAsync(employee.Id);
            stored!.Deactivate();
            await db.SaveChangesAsync();
        }

        var response = await GetDayAsync(await LoginAndGetTokenAsync());

        var agenda = await response.Content.ReadFromJsonAsync<PanelDayDto>();
        var marta = Assert.Single(agenda!.Employees, e => e.Id == employee.Id);
        Assert.Empty(marta.WorkingIntervals);
        Assert.Equal("Marta", Assert.Single(agenda.Appointments, a => a.Id == booked!.Id).EmployeeName);
    }
}
