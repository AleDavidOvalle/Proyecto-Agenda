using Agenda.Application.Auth;
using Agenda.Application.Common;
using Agenda.Application.Configuration;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Application;

/// <summary>Las reglas de los usuarios del panel (D-26), sin base de datos.</summary>
public class StaffUserAdministrationTests
{
    private readonly FakeStaffUsers _users = new();
    private readonly FakeVersions _versions = new();
    private readonly StaffUserAdministration _administration;
    private readonly StaffUser _owner;

    public StaffUserAdministrationTests()
    {
        _administration = new StaffUserAdministration(_users, new FakeHasher(), _versions);
        _owner = Add("admin@barberia.com", "Administrador", StaffRole.Owner);
    }

    private StaffUser Add(string email, string name, StaffRole role)
    {
        var user = StaffUser.Create(email, name, FakeHasher.HashOf("Secreta123!"), role);
        _users.Items.Add(user);
        return user;
    }

    [Fact]
    public async Task Create_SavesTheUserWithTheHashOfItsPassword()
    {
        var created = await _administration.CreateAsync(
            new CreateUserCommand(" Sofía ", "Sofia@Barberia.com", "Staff", "inicial-123"), _owner.Id, default);

        Assert.Equal(("Sofía", "sofia@barberia.com", "Staff", true, false),
            (created.Name, created.Email, created.Role, created.IsActive, created.IsYou));
        var stored = Assert.Single(_users.Items, u => u.Id == created.Id);
        Assert.Equal(FakeHasher.HashOf("inicial-123"), stored.PasswordHash);
        Assert.Equal(1, _users.Saves);
    }

    [Fact]
    public async Task Create_WithAnEmailThatIsTaken_Throws_EvenWithOtherCase()
    {
        await Assert.ThrowsAsync<EmailInUseException>(() => _administration.CreateAsync(
            new CreateUserCommand("Otro", "ADMIN@barberia.com", "Staff", "inicial-123"), _owner.Id, default));

        Assert.Single(_users.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("corta12")] // 7 caracteres.
    public async Task Create_WithAShortPassword_Throws_AndSavesNothing(string password)
    {
        var error = await Assert.ThrowsAsync<DomainException>(() => _administration.CreateAsync(
            new CreateUserCommand("Sofía", "sofia@barberia.com", "Staff", password), _owner.Id, default));

        Assert.Equal("La contraseña debe tener al menos 8 caracteres.", error.Message);
        Assert.Equal(0, _users.Saves);
    }

    [Theory]
    [InlineData("1")] // Enum.TryParse lo aceptaría como Staff.
    [InlineData("owner")]
    [InlineData("Admin")]
    public async Task Create_WithAnUnknownRole_Throws(string role) =>
        await Assert.ThrowsAsync<DomainException>(() => _administration.CreateAsync(
            new CreateUserCommand("Sofía", "sofia@barberia.com", role, "inicial-123"), _owner.Id, default));

    [Fact]
    public async Task Update_ChangesNameEmailAndRole_OfAnotherUser()
    {
        var staff = Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        var updated = await _administration.UpdateAsync(
            staff.Id, new UpdateUserCommand("Sofía", "sofia@barberia.com", "Owner", "v1"), _owner.Id, default);

        Assert.Equal(("Sofía", "sofia@barberia.com", "Owner"), (updated.Name, updated.Email, updated.Role));
        Assert.Equal(["v1"], _versions.Expected); // Se guarda a partir de la versión que leyó el panel (D-27).
    }

    [Fact]
    public async Task Update_KeepingItsOwnEmail_IsNotAConflict()
    {
        var updated = await _administration.UpdateAsync(
            _owner.Id, new UpdateUserCommand("Dueño", "admin@barberia.com", "Owner", "v1"), _owner.Id, default);

        Assert.Equal("Dueño", updated.Name);
    }

    [Fact]
    public async Task Update_ToAnEmailOfAnotherUser_Throws()
    {
        var staff = Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        await Assert.ThrowsAsync<EmailInUseException>(() => _administration.UpdateAsync(
            staff.Id, new UpdateUserCommand("Recepción", "admin@barberia.com", "Staff", "v1"), _owner.Id, default));
    }

    [Fact]
    public async Task NobodyCanChangeTheirOwnRole()
    {
        var error = await Assert.ThrowsAsync<DomainException>(() => _administration.UpdateAsync(
            _owner.Id, new UpdateUserCommand("Administrador", "admin@barberia.com", "Staff", "v1"), _owner.Id, default));

        Assert.Equal("No puedes cambiar tu propio rol. Pídeselo a otro dueño.", error.Message);
        Assert.Equal(StaffRole.Owner, _owner.Role);
    }

    [Fact]
    public async Task NobodyCanDeactivateThemselves()
    {
        await Assert.ThrowsAsync<DomainException>(() => _administration.SetActiveAsync(_owner.Id, false, _owner.Id, default));

        Assert.True(_owner.IsActive);
    }

    [Fact]
    public async Task Deactivate_AnotherUser_KeepsItButInactive()
    {
        var staff = Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        var result = await _administration.SetActiveAsync(staff.Id, false, _owner.Id, default);

        Assert.False(result.IsActive);
        Assert.Contains(staff, _users.Items);
    }

    [Fact]
    public async Task SetPassword_ReplacesTheHash()
    {
        var staff = Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        await _administration.SetPasswordAsync(
            staff.Id, new SetPasswordCommand("nueva-clave-1"), _owner.Id, default);

        Assert.Equal(FakeHasher.HashOf("nueva-clave-1"), staff.PasswordHash);
    }

    [Fact]
    public async Task SetPassword_ForAnUnknownUser_Throws() =>
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _administration.SetPasswordAsync(
                Guid.NewGuid(), new SetPasswordCommand("nueva-clave-1"), _owner.Id, default));

    [Fact]
    public async Task SetPassword_OfYourself_Throws_BecauseItWouldSkipTheCurrentOne()
    {
        var before = _owner.PasswordHash;

        await Assert.ThrowsAsync<DomainException>(() => _administration.SetPasswordAsync(
            _owner.Id, new SetPasswordCommand("nueva-clave-1"), _owner.Id, default));

        Assert.Equal(before, _owner.PasswordHash);
        Assert.Equal(0, _users.Saves);
    }

    [Fact]
    public async Task GetAll_MarksTheUserWhoAsks()
    {
        Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        var users = await _administration.GetAllAsync(_owner.Id, default);

        Assert.Equal([("Administrador", true), ("Recepción", false)], users.Select(u => (u.Name, u.IsYou)));
    }

    [Fact]
    public async Task CurrentRole_IsReadFromTheUser_AndIsNullIfItWasDeactivated()
    {
        var auth = new AuthService(_users, new FakeHasher(), null!, null!);
        var staff = Add("recepcion@barberia.com", "Recepción", StaffRole.Staff);

        Assert.Equal(StaffRole.Staff, await auth.GetCurrentRoleAsync(staff.Id, 0, default));
        staff.Update(staff.Email, staff.Name, StaffRole.Owner);
        Assert.Equal(StaffRole.Owner, await auth.GetCurrentRoleAsync(staff.Id, 0, default));
        staff.Deactivate();
        Assert.Null(await auth.GetCurrentRoleAsync(staff.Id, 0, default));
        Assert.Null(await auth.GetCurrentRoleAsync(Guid.NewGuid(), 0, default));
    }
}
