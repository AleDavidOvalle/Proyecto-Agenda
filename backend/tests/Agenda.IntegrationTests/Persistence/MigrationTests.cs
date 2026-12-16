using Agenda.Domain.Appointments;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;
using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Testcontainers.MsSql;

namespace Agenda.IntegrationTests.Persistence;

/// <summary>
/// Las migraciones editadas a mano, aplicadas sobre una base con datos del esquema anterior:
/// AddRemindersAndManyCancellationCodes (el link del correo ya enviado sigue funcionando) y AddStaffUserRole (los
/// usuarios que ya existían quedan como dueños).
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

        // Todo se inserta como era en ese esquema: el modelo actual tiene columnas que entonces no existían (por
        // ejemplo, la versión de D-27).
        var service = new { Id = Guid.CreateVersion7() };
        var employee = new { Id = Guid.CreateVersion7() };
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Services (Id, Name, DurationMinutes, Price, IsActive)
            VALUES ({service.Id}, 'Corte', 30, 25000, 1)
            """);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Employees (Id, Name, IsActive, ServiceIds, DaysOff)
            VALUES ({employee.Id}, 'Laura', 1, '[]', '[]')
            """);

        // La cita sí cambia: se inserta como era antes, con el hash en una columna de Appointments.
        var code = LinkCode.Generate();
        var appointmentId = Guid.CreateVersion7();
        var startUtc = DateTime.UtcNow.Date.AddDays(5).AddHours(14);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO Appointments
                (Id, EmployeeId, ServiceId, StartUtc, EndUtc, CustomerName, CustomerEmail, CustomerPhone, Status, CancellationCodeHash)
            VALUES
                ({appointmentId}, {employee.Id}, {service.Id}, {startUtc}, {startUtc.AddMinutes(30)},
                 'Ana', 'ana@correo.com', '300', 'Confirmed', {LinkCode.Hash(code)})
            """);

        await db.Database.MigrateAsync();

        await using var after = CreateContext();
        var appointment = await after.Appointments.SingleAsync(a => a.Id == appointmentId);
        Assert.True(appointment.MatchesCancellationCode(code));
        Assert.Equal(startUtc.AddHours(-24), appointment.ReminderDueUtc);
    }

    [Fact]
    public async Task ExistingStaffUsers_BecomeOwners_SoNobodyLosesAccess()
    {
        await using var db = CreateContext();
        await db.GetService<IMigrator>().MigrateAsync("20261211150852_AddAppointmentStatusHistory");

        // El usuario se inserta como era antes de D-25, sin rol.
        var userId = Guid.CreateVersion7();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO StaffUsers (Id, Email, Name, PasswordHash, IsActive)
            VALUES ({userId}, 'admin@barberia.com', 'Administrador', 'hash', 1)
            """);

        await db.Database.MigrateAsync();

        await using var after = CreateContext();
        Assert.Equal(StaffRole.Owner, (await after.StaffUsers.SingleAsync(u => u.Id == userId)).Role);
    }
}
