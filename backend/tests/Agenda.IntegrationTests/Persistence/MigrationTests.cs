using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.MsSql;

namespace Agenda.IntegrationTests.Persistence;

/// <summary>
/// La migración AddRemindersAndManyCancellationCodes se editó a mano para no perder datos. Esta prueba la aplica sobre
/// una base con una cita del esquema anterior y revisa que el link del correo ya enviado siga funcionando.
/// </summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private const string PreviousMigration = "20261209172349_AddOutboxAndCancellationCode";

    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private AgendaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AgendaDbContext>().UseSqlServer(_container.GetConnectionString()).Options);

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    [Fact]
    public async Task ExistingCancelLinks_KeepWorking_AndFutureAppointmentsGetTheirReminder()
    {
        await using var db = CreateContext();
        await db.GetService<IMigrator>().MigrateAsync(PreviousMigration);

        // Servicios y empleados no cambian en esta migración: se pueden guardar con el modelo actual.
        var service = Service.Create("Corte", TimeSpan.FromMinutes(30), 25_000m);
        var employee = Employee.Create("Laura");
        db.AddRange(service, employee);
        await db.SaveChangesAsync();

        // La cita sí cambia: se inserta como era antes, con el hash en una columna de Appointments.
        var code = CancellationCode.Generate();
        var appointmentId = Guid.CreateVersion7();
        var startUtc = DateTime.UtcNow.Date.AddDays(5).AddHours(14);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Appointments
                (Id, EmployeeId, ServiceId, StartUtc, EndUtc, CustomerName, CustomerEmail, CustomerPhone, Status, CancellationCodeHash)
            VALUES
                ({appointmentId}, {employee.Id}, {service.Id}, {startUtc}, {startUtc.AddMinutes(30)},
                 'Ana', 'ana@correo.com', '300', 'Confirmed', {CancellationCode.Hash(code)})
            """);

        await db.Database.MigrateAsync();

        await using var after = CreateContext();
        var appointment = await after.Appointments.SingleAsync(a => a.Id == appointmentId);
        Assert.True(appointment.MatchesCancellationCode(code));
        Assert.Equal(startUtc.AddHours(-24), appointment.ReminderDueUtc);
    }
}
