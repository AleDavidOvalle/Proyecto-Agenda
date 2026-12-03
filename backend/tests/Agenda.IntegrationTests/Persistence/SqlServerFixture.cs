using Agenda.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace Agenda.IntegrationTests.Persistence;

/// <summary>Levanta un SQL Server real y limpio en Docker, le aplica las migraciones y lo apaga al terminar.</summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public AgendaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AgendaDbContext>().UseSqlServer(_container.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
