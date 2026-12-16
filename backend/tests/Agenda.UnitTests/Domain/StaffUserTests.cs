using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.UnitTests.Domain;

public class StaffUserTests
{
    [Fact]
    public void Create_NormalizesTheEmail_AndStartsActive()
    {
        var user = StaffUser.Create("  Admin@Barberia.COM ", " Ana ", "hash", StaffRole.Staff);

        Assert.Equal("admin@barberia.com", user.Email);
        Assert.Equal("Ana", user.Name);
        Assert.True(user.IsActive);
        Assert.Equal(StaffRole.Staff, user.Role);
    }

    [Fact]
    public void Create_UnknownRole_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => StaffUser.Create("ana@barberia.com", "Ana", "hash", (StaffRole)7));

    [Theory]
    [InlineData("")]
    [InlineData("no-es-correo")]
    public void Create_InvalidEmail_Throws(string email) =>
        Assert.Throws<DomainException>(() => StaffUser.Create(email, "Ana", "hash", StaffRole.Staff));

    [Fact]
    public void Create_WithoutName_Throws() =>
        Assert.Throws<DomainException>(() => StaffUser.Create("ana@barberia.com", " ", "hash", StaffRole.Staff));

    [Fact]
    public void Deactivate_TheUserIsKept_ButIsNoLongerActive()
    {
        var user = StaffUser.Create("ana@barberia.com", "Ana", "hash", StaffRole.Staff);

        user.Deactivate();

        Assert.False(user.IsActive);
    }

    [Fact]
    public void Update_ChangesEmailNameAndRole_WithTheSameRules()
    {
        var user = StaffUser.Create("ana@barberia.com", "Ana", "hash", StaffRole.Staff);

        user.Update(" Sofia@Barberia.com ", " Sofía ", StaffRole.Owner);

        Assert.Equal(("sofia@barberia.com", "Sofía", StaffRole.Owner), (user.Email, user.Name, user.Role));
        Assert.Throws<DomainException>(() => user.Update("no-es-correo", "Sofía", StaffRole.Owner));
        Assert.Throws<DomainException>(() => user.Update("sofia@barberia.com", " ", StaffRole.Owner));
    }

    [Fact]
    public void ChangePasswordHash_StartsANewSessionVersion_ButEditingTheUserDoesNot()
    {
        var user = StaffUser.Create("ana@barberia.com", "Ana", "hash", StaffRole.Staff);

        user.Update("ana@barberia.com", "Ana María", StaffRole.Owner);
        Assert.Equal(0, user.SessionVersion);

        user.ChangePasswordHash("otro-hash");
        Assert.Equal(("otro-hash", 1), (user.PasswordHash, user.SessionVersion));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234567")]
    public void EnsureValidPassword_LessThanEightCharacters_Throws(string password) =>
        Assert.Throws<DomainException>(() => StaffUser.EnsureValidPassword(password));

    [Fact]
    public void EnsureValidPassword_EightCharacters_IsAccepted() => StaffUser.EnsureValidPassword("12345678");
}
