using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Agenda.Infrastructure.Persistence;

/// <summary>Solo la usa `dotnet ef` para crear y aplicar migraciones sin arrancar la API.</summary>
internal sealed class AgendaDbContextFactory : IDesignTimeDbContextFactory<AgendaDbContext>
{
    private const string LocalConnection =
        "Server=localhost;Database=Agenda;Trusted_Connection=True;TrustServerCertificate=True";

    public AgendaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("AGENDA_CONNECTION") ?? LocalConnection;
        var options = new DbContextOptionsBuilder<AgendaDbContext>().UseSqlServer(connectionString).Options;
        return new AgendaDbContext(options);
    }
}
