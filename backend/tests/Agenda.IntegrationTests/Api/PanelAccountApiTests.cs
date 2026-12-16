using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Agenda.Application.Auth;
using Agenda.Application.Configuration;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.IntegrationTests.Api;

/// <summary>Cada persona cambia su propia contraseña (D-28), con la API completa y SQL Server real.</summary>
public class PanelAccountApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Password = "Secreta123!"; // La que pone ApiFactory.
    private const string NewPassword = "nueva-clave-1";

    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> PutAsync(string url, string? token, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> ChangePasswordAsync(string? token, string current, string next) =>
        PutAsync("/api/panel/account/password", token, new ChangePasswordCommand(current, next));

    private async Task<HttpStatusCode> AgendaStatusAsync(string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/panel/agenda?date=2027-01-04");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (await _client.SendAsync(request)).StatusCode;
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));

    [Fact]
    public async Task ChangingYourPassword_KeepsThisSession_AndEndsTheOthers()
    {
        // Con el rol Staff: no hace falta ser dueño para cambiar la propia.
        var (user, token) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var otherLogin = await LoginAsync(user.Email, Password);
        var otherToken = (await otherLogin.Content.ReadFromJsonAsync<LoginResultDto>())!.AccessToken;

        var response = await ChangePasswordAsync(token, Password, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = (await response.Content.ReadFromJsonAsync<LoginResultDto>())!;
        Assert.Equal(("Recepción", "Staff"), (session.Name, session.Role));
        Assert.Equal(HttpStatusCode.OK, await AgendaStatusAsync(session.AccessToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await AgendaStatusAsync(otherToken));
        Assert.Equal(HttpStatusCode.Unauthorized, await AgendaStatusAsync(token));

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task AWrongCurrentPassword_Returns400_AndTheSessionGoesOn()
    {
        var (user, token) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);

        var response = await ChangePasswordAsync(token, "no-es-esta", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("La contraseña actual no es correcta.",
            (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        Assert.Equal(HttpStatusCode.OK, await AgendaStatusAsync(token));
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, Password)).StatusCode);
    }

    [Fact]
    public async Task WithoutASession_Returns401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await ChangePasswordAsync(null, Password, NewPassword)).StatusCode);

    [Fact]
    public async Task AnOwner_CannotSkipTheCurrentPassword_ThroughTheUsersEndpoint()
    {
        var (owner, token) = await factory.CreatePanelUserAndLoginAsync();

        var response = await PutAsync($"/api/panel/users/{owner.Id}/password", token, new SetPasswordCommand(NewPassword));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(owner.Email, Password)).StatusCode);
    }
}
