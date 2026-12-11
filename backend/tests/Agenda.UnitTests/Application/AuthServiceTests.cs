using Agenda.Application.Abstractions;
using Agenda.Application.Auth;
using Agenda.Application.Common;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Application;

/// <summary>
/// Las reglas del login, sin base de datos ni JWT real: las dependencias son implementaciones falsas y simples.
/// </summary>
public class AuthServiceTests
{
    private const string Password = "Secreta123!";

    private readonly FakeUsers _users = new();
    private readonly AuthService _auth;

    public AuthServiceTests() => _auth = new AuthService(_users, new FakeHasher(), new FakeTokens());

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

        Assert.Equal($"token-de-{user.Id}", result.AccessToken);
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

    private sealed class FakeUsers : IStaffUserRepository
    {
        public List<StaffUser> Items { get; } = [];

        public Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
            Task.FromResult(Items.FirstOrDefault(u => u.Email == normalizedEmail));

        public Task<IReadOnlyList<StaffUser>> GetByIdsAsync(
            IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<StaffUser>>(Items.Where(u => ids.Contains(u.Id)).ToList());
    }

    private sealed class FakeHasher : IPasswordHasher
    {
        public static string HashOf(string password) => $"hash:{password}";

        public string Hash(string password) => HashOf(password);

        public bool Verify(string passwordHash, string password) => passwordHash == HashOf(password);
    }

    private sealed class FakeTokens : IAccessTokenIssuer
    {
        public AccessToken Issue(StaffUser user) => new($"token-de-{user.Id}", DateTimeOffset.UnixEpoch);
    }
}
