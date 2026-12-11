using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

/// <param name="Role">"Owner" o "Staff" (D-25): el panel lo usa para mostrar solo las secciones que el usuario puede
/// abrir. Quien decide es la API, con el rol que va en el token.</param>
public sealed record LoginResultDto(string AccessToken, DateTimeOffset ExpiresAt, string Name, string Role);

public sealed class AuthService(IStaffUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokens)
{
    public async Task<LoginResultDto> LoginAsync(LoginCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(command.Password))
            throw new InvalidCredentialsException();

        string email;
        try
        {
            email = StaffUser.NormalizeEmail(command.Email);
        }
        catch (DomainException)
        {
            throw new InvalidCredentialsException(); // Un correo mal escrito tampoco revela nada distinto.
        }

        var user = await users.GetByEmailAsync(email, cancellationToken);
        if (user is null || !user.IsActive || !hasher.Verify(user.PasswordHash, command.Password))
            throw new InvalidCredentialsException();

        var token = tokens.Issue(user);
        return new LoginResultDto(token.Token, token.ExpiresAt, user.Name, user.Role.ToString());
    }

    /// <summary>
    /// El rol actual del usuario del token, o null si ya no existe o está desactivado (D-26). La API lo pregunta en cada
    /// petición: así un cambio de rol o una desactivación se notan de inmediato, no cuando vence el token.
    /// </summary>
    public async Task<StaffRole?> GetCurrentRoleAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.GetAsync(userId, cancellationToken);
        return user is { IsActive: true } ? user.Role : null;
    }
}
