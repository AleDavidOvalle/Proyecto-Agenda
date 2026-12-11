using System.Net.Http.Json;
using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Domain.Staff;
using Agenda.Infrastructure.Email;
using Agenda.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;

namespace Agenda.IntegrationTests.Api;

/// <summary>Levanta la API completa en memoria, conectada a un SQL Server real en Docker.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    /// <summary>La clave con la que la API de prueba firma y valida los tokens.</summary>
    public const string JwtSigningKey = "clave-de-las-pruebas-de-integracion-0123456789";

    /// <summary>Los correos "enviados" por la API de prueba.</summary>
    public FakeEmailSender Emails { get; } = new();

    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing"); // Sin datos de ejemplo: cada prueba crea los suyos.
        builder.UseSetting("ConnectionStrings:Agenda", _container.GetConnectionString());
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);

        // Los procesos en segundo plano no corren solos: las pruebas los llaman cuando quieren, con un envío falso.
        builder.UseSetting("Jobs:Enabled", "false");
        builder.ConfigureTestServices(services => services.AddSingleton<IEmailSender>(Emails));
    }

    /// <summary>
    /// Crea un usuario del panel con un correo único, inicia sesión con él y devuelve el token. Por defecto es dueño,
    /// para que pueda usar todo el panel (D-25).
    /// </summary>
    public async Task<string> LoginAsNewPanelUserAsync(string name = "Ana", StaffRole role = StaffRole.Owner) =>
        (await CreatePanelUserAndLoginAsync(name, role)).Token;

    /// <summary>Como <see cref="LoginAsNewPanelUserAsync"/>, pero devuelve también el usuario.</summary>
    public async Task<(StaffUser User, string Token)> CreatePanelUserAndLoginAsync(
        string name = "Ana", StaffRole role = StaffRole.Owner)
    {
        const string password = "Secreta123!";
        var hasher = Services.GetRequiredService<IPasswordHasher>();
        var user = StaffUser.Create($"{Guid.NewGuid():N}@barberia.com", name, hasher.Hash(password), role);
        await using (var db = CreateDbContext())
        {
            db.Add(user);
            await db.SaveChangesAsync();
        }

        var response = await CreateClient().PostAsJsonAsync("/api/auth/login", new LoginCommand(user.Email, password));
        response.EnsureSuccessStatusCode();
        return (user, (await response.Content.ReadFromJsonAsync<LoginResultDto>())!.AccessToken);
    }

    public AgendaDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<AgendaDbContext>().UseSqlServer(_container.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _container.DisposeAsync();
    }
}
