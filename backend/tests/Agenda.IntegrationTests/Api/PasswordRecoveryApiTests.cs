using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Agenda.Application.Auth;
using Agenda.Domain.Staff;
using Agenda.Infrastructure.Email;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.IntegrationTests.Api;

/// <summary>Recuperar la contraseña con el link del correo (D-29), con la API completa y SQL Server real.</summary>
public partial class PasswordRecoveryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string NewPassword = "nueva-clave-1";

    private readonly HttpClient _client = factory.CreateClient();

    [GeneratedRegex(@"/panel/restablecer\?codigo=(?<code>\S+)")]
    private static partial Regex ResetLink();

    private Task<HttpResponseMessage> RequestAsync(string email) =>
        _client.PostAsJsonAsync("/api/auth/password-reset-request", new RequestPasswordResetCommand(email));

    private Task<HttpResponseMessage> ResetAsync(string code, string password = NewPassword) =>
        _client.PostAsJsonAsync("/api/auth/password-reset", new ResetPasswordCommand(code, password));

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _client.PostAsJsonAsync("/api/auth/login", new LoginCommand(email, password));

    /// <summary>Pide el link, "envía" los correos pendientes y devuelve el código que recibió la persona.</summary>
    private async Task<string> ReceiveCodeAsync(string email)
    {
        Assert.Equal(HttpStatusCode.NoContent, (await RequestAsync(email)).StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync(CancellationToken.None);
        return ResetLink().Match(factory.Emails.Sent.Single(m => m.To == email).Body).Groups["code"].Value;
    }

    [Fact]
    public async Task TheLinkInTheEmail_SetsANewPassword_Once_AndEndsTheOpenSessions()
    {
        var (user, token) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var code = await ReceiveCodeAsync(user.Email);

        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(code)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, "Secreta123!")).StatusCode);
        var agenda = new HttpRequestMessage(HttpMethod.Get, "/api/panel/agenda?date=2027-01-04");
        agenda.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.SendAsync(agenda)).StatusCode);

        var again = await ResetAsync(code, "otra-clave-22");
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal("Este link ya no sirve: venció o ya se usó. Pide uno nuevo.",
            (await again.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [Fact]
    public async Task TheSameLinkUsedTwiceAtOnce_WorksForOnlyOne()
    {
        var (user, _) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var code = await ReceiveCodeAsync(user.Email);

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => ResetAsync(code, $"clave-numero-{i}")));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.NoContent);
        await using var db = factory.CreateDbContext();
        Assert.Equal(1, (await db.StaffUsers.SingleAsync(u => u.Id == user.Id)).SessionVersion);
    }

    [Fact]
    public async Task AnUnknownEmail_GetsTheSameAnswer_AndNoEmail()
    {
        var email = $"{Guid.NewGuid():N}@barberia.com";

        Assert.Equal(HttpStatusCode.NoContent, (await RequestAsync(email)).StatusCode);

        await using var db = factory.CreateDbContext();
        Assert.False(await db.OutboxEmails.AnyAsync(e => e.To == email));
    }

    [Fact]
    public async Task TheDatabase_NeverKeepsAUsableCode_AfterSendingTheEmail()
    {
        var (user, _) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);

        var code = await ReceiveCodeAsync(user.Email);

        await using var db = factory.CreateDbContext();
        Assert.DoesNotContain(code, (await db.OutboxEmails.SingleAsync(e => e.To == user.Email)).Body);
        Assert.NotEqual(code, (await db.PasswordResets.SingleAsync(r => r.StaffUserId == user.Id)).CodeHash);
    }

    [Fact]
    public async Task AnExpiredLink_Returns404()
    {
        var (user, _) = await factory.CreatePanelUserAndLoginAsync("Recepción", StaffRole.Staff);
        var (reset, code) = PasswordReset.Issue(user, DateTime.UtcNow - PasswordReset.Lifetime);
        await using (var db = factory.CreateDbContext())
        {
            db.Add(reset);
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.NotFound, (await ResetAsync(code)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Email, "Secreta123!")).StatusCode);
    }
}
