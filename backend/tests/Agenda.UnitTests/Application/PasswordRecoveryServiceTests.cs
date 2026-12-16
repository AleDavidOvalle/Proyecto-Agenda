using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Application;

/// <summary>Recuperar la contraseña con el link del correo (D-29), sin base de datos y con un reloj que se mueve a mano.</summary>
public class PasswordRecoveryServiceTests
{
    private const string NewPassword = "nueva-clave-1";
    private const string LinkStart = "http://localhost:4200/panel/restablecer?codigo=";

    private readonly FakeStaffUsers _users = new();
    private readonly FakeResets _resets = new();
    private readonly FakeOutbox _outbox = new();
    private readonly FakeClock _clock = new();
    private readonly PasswordRecoveryService _recovery;
    private readonly StaffUser _ana =
        StaffUser.Create("ana@barberia.com", "Ana", FakeHasher.HashOf("olvidada-1"), StaffRole.Staff);

    public PasswordRecoveryServiceTests()
    {
        _users.Items.Add(_ana);
        _recovery = new PasswordRecoveryService(_users, _resets, new FakeHasher(), _outbox,
            new StaffEmails(new PublicLinks("http://localhost:4200"), new BusinessProfile("Barbería La Navaja")), _clock);
    }

    /// <summary>Pide el link y devuelve el código que llegó en el correo.</summary>
    private async Task<string> RequestCodeAsync()
    {
        await _recovery.RequestAsync(new RequestPasswordResetCommand("ana@barberia.com"), default);
        var link = _outbox.Messages[^1].Body.Split('\n').Single(line => line.StartsWith(LinkStart));
        return link[LinkStart.Length..].Trim();
    }

    private Task ResetAsync(string code, string password = NewPassword) =>
        _recovery.ResetAsync(new ResetPasswordCommand(code, password), default);

    [Fact]
    public async Task Request_SendsALink_AndKeepsOnlyTheHashOfItsCode()
    {
        var code = await RequestCodeAsync();

        Assert.Equal("ana@barberia.com", Assert.Single(_outbox.Messages).To);
        Assert.Equal(LinkCode.Hash(code), Assert.Single(_resets.Items).CodeHash);
        Assert.Equal(1, _users.Saves);
    }

    [Theory]
    [InlineData("nadie@barberia.com")]
    [InlineData("no-es-correo")]
    [InlineData("")]
    public async Task Request_ForAnUnknownEmail_EndsTheSameWay_AndSendsNothing(string email)
    {
        await _recovery.RequestAsync(new RequestPasswordResetCommand(email), default);

        Assert.Empty(_outbox.Messages);
        Assert.Empty(_resets.Items);
    }

    [Fact]
    public async Task Request_ForADeactivatedUser_SendsNothing()
    {
        _ana.Deactivate();

        await _recovery.RequestAsync(new RequestPasswordResetCommand("ana@barberia.com"), default);

        Assert.Empty(_outbox.Messages);
    }

    [Fact]
    public async Task Request_RepeatedRightAway_SendsOnlyOneEmail_UntilTheIntervalPasses()
    {
        await RequestCodeAsync();
        await RequestCodeAsync();
        Assert.Single(_outbox.Messages);

        _clock.Advance(PasswordRecoveryService.MinimumInterval);
        await RequestCodeAsync();
        Assert.Equal(2, _outbox.Messages.Count);
    }

    [Fact]
    public async Task Reset_ChangesThePassword_EndsTheSessions_AndTheLinkWorksOnlyOnce()
    {
        var code = await RequestCodeAsync();

        await ResetAsync(code);

        Assert.Equal((FakeHasher.HashOf(NewPassword), 1), (_ana.PasswordHash, _ana.SessionVersion));
        var error = await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(code, "otra-clave-22"));
        Assert.Equal("Este link ya no sirve: venció o ya se usó. Pide uno nuevo.", error.Message);
        Assert.Equal(FakeHasher.HashOf(NewPassword), _ana.PasswordHash);
    }

    [Fact]
    public async Task Reset_WorksUntilThirtyMinutes_AndNotAfter()
    {
        var code = await RequestCodeAsync();

        _clock.Advance(TimeSpan.FromMinutes(30));
        await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(code));

        _clock.Advance(TimeSpan.FromSeconds(-1));
        await ResetAsync(code);
    }

    [Fact]
    public async Task Reset_AfterThePasswordChangedAnotherWay_Fails()
    {
        var code = await RequestCodeAsync();
        _ana.ChangePasswordHash(FakeHasher.HashOf("la-puso-el-dueño"));

        await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(code));
    }

    [Fact]
    public async Task Reset_OfADeactivatedUser_Fails()
    {
        var code = await RequestCodeAsync();
        _ana.Deactivate();

        await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(code));
    }

    [Fact]
    public async Task Reset_WithAnUnknownCode_Fails()
    {
        await RequestCodeAsync();

        await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(LinkCode.Generate()));
        await Assert.ThrowsAsync<NotFoundException>(() => ResetAsync(""));
    }

    [Fact]
    public async Task Reset_WithAShortPassword_Fails_AndTheLinkStillWorks()
    {
        var code = await RequestCodeAsync();

        await Assert.ThrowsAsync<DomainException>(() => ResetAsync(code, "corta12"));

        await ResetAsync(code);
    }

    [Theory]
    [InlineData("http://x/panel/restablecer?codigo=abc-_1\nfin", "http://x/panel/restablecer?codigo=(oculto)\nfin")]
    [InlineData("http://x/cancelar?cita=1&codigo=abc", "http://x/cancelar?cita=1&codigo=(oculto)")]
    [InlineData("Sin links.", "Sin links.")]
    public void HideCodes_LeavesTheRestOfTheEmail(string body, string expected) =>
        Assert.Equal(expected, PublicLinks.HideCodes(body));

    private sealed class FakeResets : IPasswordResetRepository
    {
        public List<PasswordReset> Items { get; } = [];

        public void Add(PasswordReset reset) => Items.Add(reset);

        public Task<PasswordReset?> GetByCodeHashAsync(string codeHash, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(r => r.CodeHash == codeHash));

        public Task<bool> AnyRequestedAfterAsync(Guid staffUserId, DateTime utc, CancellationToken cancellationToken) =>
            Task.FromResult(Items.Any(r => r.StaffUserId == staffUserId && r.RequestedUtc > utc));
    }

    private sealed class FakeOutbox : IEmailOutbox
    {
        public List<EmailMessage> Messages { get; } = [];

        public void Enqueue(EmailMessage message) => Messages.Add(message);
    }

    private sealed class FakeClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 16, 15, 0, 0, TimeSpan.Zero);

        public void Advance(TimeSpan time) => _now += time;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
