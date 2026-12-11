using System.Net;
using System.Net.Http.Headers;
using Agenda.Application.Abstractions;
using Agenda.Application.Cancellation;
using Agenda.Application.Reminders;
using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;

namespace Agenda.IntegrationTests.Api;

/// <summary>
/// Dos cambios a la misma cita al mismo tiempo (D-23): el que guarda primero gana y el otro no se guarda. Con SQL
/// Server real, porque quien lo impide es la columna rowversion.
/// </summary>
public class ConcurrencyApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Una cita confirmada que empieza en 23 horas, así que ya le toca el recordatorio, y su código.</summary>
    private async Task<(Appointment Appointment, string Code)> SeedAsync()
    {
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        employee.AssignService(service.Id);

        var start = DateTime.UtcNow.AddHours(23);
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, start.Minute / 15 * 15, 0, DateTimeKind.Utc);
        var bookedAt = start.AddDays(-3);
        var appointment = Appointment.Book(employee, service, start,
            new Customer("Ana", $"{Guid.NewGuid():N}@correo.com", "300"), bookedAt);
        var code = appointment.IssueCancellationCode(bookedAt);

        await using var db = factory.CreateDbContext();
        db.AddRange(service, employee, appointment);
        await db.SaveChangesAsync();
        return (appointment, code);
    }

    /// <summary>El cliente cancela con su link, con el flujo de verdad y en su propio scope (otra conexión).</summary>
    private Func<Task> CustomerCancels(Appointment appointment, string code) => async () =>
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CustomerCancellationService>()
            .CancelAsync(appointment.Id, code, CancellationToken.None);
    };

    private async Task<(Appointment Stored, List<string> Subjects)> ReloadAsync(Appointment appointment)
    {
        await using var db = factory.CreateDbContext();
        var stored = await db.Appointments.SingleAsync(a => a.Id == appointment.Id);
        var subjects = await db.OutboxEmails.Where(e => e.To == appointment.Customer.Email).Select(e => e.Subject).ToListAsync();
        return (stored, subjects);
    }

    [Fact]
    public async Task CustomerCancelsWhileTheReminderIsBeingQueued_GetsNoReminder()
    {
        var (appointment, code) = await SeedAsync();

        // El recordatorio lee la cita confirmada y, antes de guardarla, el cliente la cancela.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var outbox = new InterleavingOutbox(
                scope.ServiceProvider.GetRequiredService<IEmailOutbox>(), CustomerCancels(appointment, code));
            var reminders = ActivatorUtilities.CreateInstance<ReminderService>(scope.ServiceProvider, outbox);
            await reminders.QueueDueRemindersAsync(CancellationToken.None);
        }

        // La siguiente vuelta, con datos frescos, tampoco lo manda: la cita ya está cancelada.
        await using (var scope = factory.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ReminderService>().QueueDueRemindersAsync(CancellationToken.None);

        var (stored, subjects) = await ReloadAsync(appointment);
        Assert.Equal(AppointmentStatus.Cancelled, stored.Status);
        Assert.Null(stored.ReminderQueuedUtc);
        Assert.Equal(["Cancelaste tu cita"], subjects.Select(s => s.Split(':')[0]));
    }

    [Fact]
    public async Task BusinessCancelsWhileTheCustomerCancels_Returns409_AndTheCustomerGetsOneEmail()
    {
        var (appointment, code) = await SeedAsync();

        // Una API igual a la de las pruebas, pero en la que el panel encola su correo justo cuando el cliente cancela.
        await using var api = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            var original = services.Single(d => d.ServiceType == typeof(IEmailOutbox));
            services.Remove(original);
            services.AddScoped<IEmailOutbox>(provider => new InterleavingOutbox(
                (IEmailOutbox)ActivatorUtilities.CreateInstance(provider, original.ImplementationType!),
                CustomerCancels(appointment, code)));
        }));
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/panel/appointments/{appointment.Id}/cancel");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await factory.LoginAsNewPanelUserAsync());

        var response = await api.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("La cita acaba de cambiar. Vuelve a cargar la página para ver cómo quedó.", problem!.Title);

        // Ganó el cliente: la cita quedó cancelada por él y le llegó un solo correo, no también el del negocio.
        var (stored, subjects) = await ReloadAsync(appointment);
        Assert.Equal(AppointmentStatus.Cancelled, stored.Status);
        Assert.Equal(["Cancelaste tu cita"], subjects.Select(s => s.Split(':')[0]));
    }
}
