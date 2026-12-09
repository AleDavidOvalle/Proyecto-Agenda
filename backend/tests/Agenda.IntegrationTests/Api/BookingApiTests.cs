using System.Net;
using System.Net.Http.Json;
using Agenda.Application.Availability;
using Agenda.Application.Booking;
using Agenda.Application.Common;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agenda.IntegrationTests.Api;

public class BookingApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly TimeSpan BogotaOffset = TimeSpan.FromHours(-5);

    // Un día futuro cualquiera: los empleados de prueba trabajan todos los días.
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(3));

    private readonly HttpClient _client = factory.CreateClient();

    private static DateTimeOffset At(int hour, int minute = 0) =>
        new(Day.ToDateTime(new TimeOnly(hour, minute)), BogotaOffset);

    /// <summary>Un servicio de 30 minutos y dos empleados que trabajan de 9:00 a 12:00 todos los días.</summary>
    private async Task<(Service Service, Employee Laura, Employee Pedro)> SeedAsync()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var laura = Employee.Create("Laura");
        var pedro = Employee.Create("Pedro");
        foreach (var employee in new[] { laura, pedro })
        {
            employee.AssignService(service.Id);
            foreach (var day in Enum.GetValues<DayOfWeek>())
                employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(12, 0));
        }

        await using var db = factory.CreateDbContext();
        db.AddRange(service, laura, pedro);
        await db.SaveChangesAsync();
        return (service, laura, pedro);
    }

    private static BookAppointmentCommand Booking(Guid serviceId, Guid? employeeId, DateTimeOffset start,
        string email = "ana@correo.com") =>
        new(serviceId, employeeId, start, "Ana Pérez", email, "3001234567");

    private Task<HttpResponseMessage> PostAsync(BookAppointmentCommand command) =>
        _client.PostAsJsonAsync("/api/appointments", command);

    private Task<List<AvailableSlotDto>?> GetAvailabilityAsync(Guid serviceId, Guid? employeeId = null) =>
        _client.GetFromJsonAsync<List<AvailableSlotDto>>(
            $"/api/availability?serviceId={serviceId}&date={Day:yyyy-MM-dd}&employeeId={employeeId}");

    [Fact]
    public async Task Availability_ReturnsTheFreeSlotsInBusinessTime()
    {
        var (service, laura, _) = await SeedAsync();

        var slots = await GetAvailabilityAsync(service.Id, laura.Id);

        // De 9:00 a 12:00 caben 11 turnos de 30 minutos (el último a las 11:30).
        Assert.Equal(11, slots!.Count);
        Assert.Equal(At(9), slots[0].Start);
        Assert.Equal(BogotaOffset, slots[0].Start.Offset);
    }

    [Fact]
    public async Task Book_ReturnsCreated_AndTheSlotIsNoLongerOffered()
    {
        var (service, laura, _) = await SeedAsync();

        var response = await PostAsync(Booking(service.Id, laura.Id, At(10)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var appointment = await response.Content.ReadFromJsonAsync<AppointmentDto>();
        Assert.Equal(At(10, 30), appointment!.End);

        var slots = await GetAvailabilityAsync(service.Id, laura.Id);
        Assert.DoesNotContain(slots!, s => s.Start == At(10));
    }

    [Fact]
    public async Task Book_SameSlotTwice_ReturnsConflict()
    {
        var (service, laura, _) = await SeedAsync();
        await PostAsync(Booking(service.Id, laura.Id, At(10)));

        var second = await PostAsync(Booking(service.Id, laura.Id, At(10)));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Book_WithAnyEmployee_PicksOneWhoIsFree()
    {
        var (service, laura, pedro) = await SeedAsync();
        await PostAsync(Booking(service.Id, laura.Id, At(10)));

        var response = await PostAsync(Booking(service.Id, employeeId: null, At(10)));

        var appointment = await response.Content.ReadFromJsonAsync<AppointmentDto>();
        Assert.Equal(pedro.Id, appointment!.EmployeeId);
    }

    [Fact]
    public async Task Book_InvalidEmail_ReturnsBadRequestWithTheMessageInSpanish()
    {
        var (service, laura, _) = await SeedAsync();

        var response = await PostAsync(Booking(service.Id, laura.Id, At(10), email: "no-es-correo"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("El correo no es válido.", problem!.Title);
    }

    [Fact]
    public async Task Book_UnknownService_ReturnsNotFound()
    {
        var response = await PostAsync(Booking(Guid.NewGuid(), null, At(10)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task TenCustomersBookingTheSameSlotAtOnce_OnlyOneGetsIt()
    {
        var (service, laura, _) = await SeedAsync();
        var email = $"{Guid.NewGuid():N}@correo.com";

        // Diez peticiones HTTP simultáneas por el mismo turno: todas ven el turno libre al consultar,
        // pero la base de datos solo deja guardar una.
        var responses = await Task.WhenAll(Enumerable.Range(0, 10)
            .Select(_ => PostAsync(Booking(service.Id, laura.Id, At(10), email))));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        // El correo se guarda en la misma transacción que la cita (D-14): las 9 reservas rechazadas no dejan correo.
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, await db.OutboxEmails.CountAsync(e => e.To == email));
    }

    [Fact]
    public async Task Business_ReturnsTheNameForThePublicPage()
    {
        var business = await _client.GetFromJsonAsync<BusinessProfile>("/api/business");

        Assert.Equal("Barbería La Navaja", business!.Name);
    }
}
