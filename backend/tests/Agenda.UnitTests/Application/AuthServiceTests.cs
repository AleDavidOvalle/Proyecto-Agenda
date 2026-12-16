using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Application;

/// <summary>
/// Las reglas del login y del cambio de la contraseña propia, sin base de datos ni JWT real: las dependencias son implementaciones falsas y simples.
/// </summary>
public class AuthServiceTests
{
    private const string Password = "Secreta123!";

    private readonly FakeStaffUsers _users = new();
    private readonly AuthService _auth;

    private readonly FakeHasher _hasher = new();
    private readonly FakeClock _clock = new();

    public AuthServiceTests() =>
        _auth = new AuthService(_users, _hasher, new FakeTokens(), new PasswordAttempts(_clock));

    private Task<LoginResultDto> LoginAsync(string password, string email = "ana@barberia.com") =>
        _auth.LoginAsync(new LoginCommand(email, password), default);

    private async Task FailAsync(int times, string email = "ana@barberia.com")
    {
        for (var i = 0; i < times; i++)
            await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginAsync("equivocada", email));
    }

    private StaffUser AddUser(string email = "ana@barberia.com", StaffRole role = StaffRole.Owner)
    {
        var user = StaffUser.Create(email, "Ana", FakeHasher.HashOf(Password), role);
        _users.Items.Add(user);
        return user;
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTheToken()
    {
        var user = AddUser();

        var result = await _auth.LoginAsync(new LoginCommand("ana@barberia.com", Password), default);

        Assert.Equal($"token-de-{user.Id}-v0", result.AccessToken);
        Assert.Equal("Ana", result.Name);
        Assert.Equal("Owner", result.Role);
    }

    [Fact]
    public async Task Login_StaffUser_ReturnsItsRole()
    {
        AddUser(role: StaffRole.Staff);

        var result = await _auth.LoginAsync(new LoginCommand("ana@barberia.com", Password), default);

        Assert.Equal("Staff", result.Role);
    }

    [Fact]
    public async Task Login_EmailWithOtherCaseAndSpaces_StillFindsTheUser()
    {
        AddUser();

        var result = await _auth.LoginAsync(new LoginCommand("  ANA@Barberia.com ", Password), default);

        Assert.Equal("Ana", result.Name);
    }

    [Theory]
    [InlineData("ana@barberia.com", "otra")] // Contraseña equivocada.
    [InlineData("nadie@barberia.com", Password)] // Correo que no existe.
    [InlineData("no-es-correo", Password)]
    [InlineData("ana@barberia.com", "")]
    public async Task Login_BadCredentials_AllFailTheSameWay(string email, string password)
    {
        AddUser();

        var error = await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginCommand(email, password), default));

        Assert.Equal("Correo o contraseña incorrectos.", error.Message);
    }

    [Fact]
    public async Task Login_DeactivatedUser_Fails()
    {
        AddUser().Deactivate();

        await Assert.ThrowsAsync<InvalidCredentialsException>(
            () => _auth.LoginAsync(new LoginCommand("ana@barberia.com", Password), default));
    }

    [Theory]
    [InlineData("ana@barberia.com")]
    [InlineData("nadie@barberia.com")] // Si solo se limitaran los que existen, el 429 revelaría cuáles son.
    public async Task Login_AfterFiveFailures_IsBlocked_WithOrWithoutAnAccount(string email)
    {
        AddUser();
        await FailAsync(5, email);

        // Ni siquiera la correcta: si no, se podría seguir probando y reconocerla.
        var error = await Assert.ThrowsAsync<TooManyAttemptsException>(() => LoginAsync(Password, email));

        Assert.Equal("Demasiados intentos fallidos. Vuelve a intentarlo en 15 minutos.", error.Message);
        Assert.Equal(5, _hasher.Verifications);
    }

    [Fact]
    public async Task Login_WorksAgain_FifteenMinutesAfterTheFirstFailure()
    {
        AddUser();
        await FailAsync(1);
        _clock.Advance(TimeSpan.FromMinutes(14.5));
        await FailAsync(4);

        var error = await Assert.ThrowsAsync<TooManyAttemptsException>(() => LoginAsync(Password));
        Assert.Equal("Demasiados intentos fallidos. Vuelve a intentarlo en 1 minuto.", error.Message);

        _clock.Advance(TimeSpan.FromSeconds(30));
        await LoginAsync(Password);
    }

    [Fact]
    public async Task Login_ACorrectPassword_ForgivesThePreviousFailures()
    {
        AddUser();

        await FailAsync(4);
        await LoginAsync(Password);
        await FailAsync(4);
        await LoginAsync(Password);
    }

    [Fact]
    public async Task Login_FailuresOfOneUser_DoNotBlockAnother()
    {
        AddUser();
        AddUser("marta@barberia.com");
        await FailAsync(5);

        await LoginAsync(Password, "marta@barberia.com");
    }

    [Fact]
    public async Task Login_ANewPassword_UnblocksTheUser()
    {
        // Quien quedó bloqueado puede entrar ya con el link de recuperación (D-29), o si el dueño le pone otra.
        var user = AddUser();
        await FailAsync(5);

        user.ChangePasswordHash(FakeHasher.HashOf("nueva-clave-1"));

        await LoginAsync("nueva-clave-1");
    }

    [Theory]
    [InlineData("nadie@barberia.com")]
    [InlineData("inactiva@barberia.com")]
    public async Task Login_WithoutAnActiveUser_StillChecksAPassword_SoItTakesTheSameTime(string email)
    {
        AddUser("inactiva@barberia.com").Deactivate();

        await FailAsync(1, email);

        Assert.Equal(1, _hasher.Verifications);
    }

    [Fact]
    public async Task ChangePassword_HasTheSameLimitForTheCurrentOne()
    {
        var user = AddUser();
        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<DomainException>(() => _auth.ChangePasswordAsync(
                user.Id, new ChangePasswordCommand("equivocada", "nueva-clave-1"), default));

        await Assert.ThrowsAsync<TooManyAttemptsException>(() => _auth.ChangePasswordAsync(
            user.Id, new ChangePasswordCommand(Password, "nueva-clave-1"), default));
    }

    [Fact]
    public async Task ChangePassword_ReplacesTheHash_AndReturnsATokenForTheNewSession()
    {
        var user = AddUser();

        var result = await _auth.ChangePasswordAsync(
            user.Id, new ChangePasswordCommand(Password, "nueva-clave-1"), default);

        Assert.Equal(FakeHasher.HashOf("nueva-clave-1"), user.PasswordHash);
        Assert.Equal(1, _users.Saves);
        Assert.Equal($"token-de-{user.Id}-v1", result.AccessToken);
    }

    [Theory]
    [InlineData("otra", "nueva-clave-1", "La contraseña actual no es correcta.")]
    [InlineData("", "nueva-clave-1", "La contraseña actual no es correcta.")]
    [InlineData(Password, "corta12", "La contraseña debe tener al menos 8 caracteres.")]
    [InlineData(Password, Password, "La contraseña nueva debe ser distinta de la actual.")]
    public async Task ChangePassword_Invalid_Throws_AndChangesNothing(string current, string next, string message)
    {
        var user = AddUser();

        var error = await Assert.ThrowsAsync<DomainException>(
            () => _auth.ChangePasswordAsync(user.Id, new ChangePasswordCommand(current, next), default));

        Assert.Equal(message, error.Message);
        Assert.Equal((FakeHasher.HashOf(Password), 0), (user.PasswordHash, user.SessionVersion));
        Assert.Equal(0, _users.Saves);
    }

    [Fact]
    public async Task CurrentRole_IsNull_ForASessionOpenedWithThePreviousPassword()
    {
        var user = AddUser();
        await _auth.ChangePasswordAsync(user.Id, new ChangePasswordCommand(Password, "nueva-clave-1"), default);

        Assert.Null(await _auth.GetCurrentRoleAsync(user.Id, sessionVersion: 0, default));
        Assert.Equal(StaffRole.Owner, await _auth.GetCurrentRoleAsync(user.Id, sessionVersion: 1, default));
    }

    private sealed class FakeTokens : IAccessTokenIssuer
    {
        public AccessToken Issue(StaffUser user) =>
            new($"token-de-{user.Id}-v{user.SessionVersion}", DateTimeOffset.UnixEpoch);
    }
}
