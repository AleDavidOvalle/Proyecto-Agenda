using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Agenda.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Agenda.Infrastructure.Persistence;

public sealed class AgendaDbContext(DbContextOptions<AgendaDbContext> options) : DbContext(options)
{
    public DbSet<Service> Services => Set<Service>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Appointment> Appointments => Set<Appointment>();

    public DbSet<StaffUser> StaffUsers => Set<StaffUser>();

    public DbSet<PasswordReset> PasswordResets => Set<PasswordReset>();

    public DbSet<OutboxEmail> OutboxEmails => Set<OutboxEmail>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AgendaDbContext).Assembly);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQL Server no guarda el tipo de fecha (UTC o local): al leer, toda fecha vuelve marcada como UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
