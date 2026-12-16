using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Auth;
using Agenda.Application.Configuration;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Agenda.IntegrationTests.Api;

/// <summary>El dueño administra los usuarios del panel (D-26), con la API completa y SQL Server real.</summary>
public class PanelUsersApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));

    private static string UniqueEmail() => $"{Guid.NewGuid():N}@barberia.com";

    /// <summary>La versión del usuario como la ve el panel en la lista (D-27).</summary>
    private async Task<string> VersionOfAsync(Guid userId, string token)
    {
        var users = await (await SendAsync(HttpMethod.Get, "/api/panel/users", token))
            .Content.ReadFromJsonAsync<List<AdminUserDto>>();
        return users!.Single(u => u.Id == userId).Version;
    }

    [Fact]
    public async Task Owner_CreatesAUser_WhoCanLogInWithTheInitialPassword()
    {
        var owner = await factory.LoginAsNewPanelUserAsync();
        var email = UniqueEmail();

        var response = await SendAsync(HttpMethod.Post, "/api/panel/users", owner,
            new CreateUserCommand("Sofía", email, "Staff", "inicial-123"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<AdminUserDto>();
        Assert.Equal(("Sofía", "Staff", true), (created!.Name, created.Role, created.IsActive));

        var login = await LoginAsync(email, "inicial-123");
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("Staff", (await login.Content.ReadFromJsonAsync<LoginResultDto>())!.Role);
    }

    [Fact]
    public async Task CreatingAUserWithATakenEmail_Returns409InSpanish()
    {
        var (existing, owner) = await factory.CreatePanelUserAndLoginAsync();

        var response = await SendAsync(HttpMethod.Post, "/api/panel/users", owner,
            new CreateUserCommand("Otra", existing.Email.ToUpperInvariant(), "Staff", "inicial-123"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("Ya hay un usuario con ese correo.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task DeactivatingAUser_EndsTheSessionTheyAlreadyHave()
    {
        // D-26: el token sigue firmado y sin vencer, pero la API revisa en cada petición que el usuario siga activo.
        var (staff, staffToken) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var owner = await factory.LoginAsNewPanelUserAsync();
        Assert.Equal(HttpStatusCode.OK,
            (await SendAsync(HttpMethod.Get, "/api/panel/agenda?date=2027-01-04", staffToken)).StatusCode);

        var deactivate = await SendAsync(HttpMethod.Post, $"/api/panel/users/{staff.Id}/deactivate", owner);

        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(HttpMethod.Get, "/api/panel/agenda?date=2027-01-04", staffToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(staff.Email, "Secreta123!")).StatusCode);
    }

    [Fact]
    public async Task ARoleChange_AppliesToTheNextRequest_WithoutLoggingInAgain()
    {
        var (other, otherToken) = await factory.CreatePanelUserAndLoginAsync("Marta", StaffRole.Owner);
        var owner = await factory.LoginAsNewPanelUserAsync();

        // Su token dice "Owner", pero la base ya dice "Staff": vale la base.
        await SendAsync(HttpMethod.Put, $"/api/panel/users/{other.Id}", owner,
            new UpdateUserCommand("Marta", other.Email, "Staff", await VersionOfAsync(other.Id, owner)));
        Assert.Equal(HttpStatusCode.Forbidden, (await SendAsync(HttpMethod.Get, "/api/panel/services", otherToken)).StatusCode);

        await SendAsync(HttpMethod.Put, $"/api/panel/users/{other.Id}", owner,
            new UpdateUserCommand("Marta", other.Email, "Owner", await VersionOfAsync(other.Id, owner)));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/panel/services", otherToken)).StatusCode);
    }

    [Fact]
    public async Task NobodyCanDeactivateThemselves_Returns400()
    {
        var (owner, token) = await factory.CreatePanelUserAndLoginAsync();

        var response = await SendAsync(HttpMethod.Post, $"/api/panel/users/{owner.Id}/deactivate", token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("No puedes desactivar tu propio usuario.", (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        await using var db = factory.CreateDbContext();
        Assert.True((await db.StaffUsers.SingleAsync(u => u.Id == owner.Id)).IsActive);
    }

    [Fact]
    public async Task ANewPassword_ReplacesTheOldOne_AndEndsTheSessionsOpenedWithIt()
    {
        var (staff, staffToken) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var owner = await factory.LoginAsNewPanelUserAsync();

        var response = await SendAsync(HttpMethod.Put, $"/api/panel/users/{staff.Id}/password", owner,
            new SetPasswordCommand("otra-clave-9"));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SendAsync(HttpMethod.Get, "/api/panel/agenda?date=2027-01-04", staffToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(staff.Email, "Secreta123!")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(staff.Email, "otra-clave-9")).StatusCode);
    }

    [Fact]
    public async Task TheList_IncludesInactiveUsers_AndMarksWhoAsks()
    {
        var (staff, _) = await factory.CreatePanelUserAndLoginAsync("Inactiva", StaffRole.Staff);
        var (owner, token) = await factory.CreatePanelUserAndLoginAsync();
        await SendAsync(HttpMethod.Post, $"/api/panel/users/{staff.Id}/deactivate", token);

        var users = await (await SendAsync(HttpMethod.Get, "/api/panel/users", token))
            .Content.ReadFromJsonAsync<List<AdminUserDto>>();

        Assert.False(Assert.Single(users!, u => u.Id == staff.Id).IsActive);
        Assert.True(Assert.Single(users!, u => u.Id == owner.Id).IsYou);
        Assert.Equal(1, users!.Count(u => u.IsYou));
    }
}
