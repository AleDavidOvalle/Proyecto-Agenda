using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword);

/// <param name="Role">"Owner" o "Staff" (D-25): el panel lo usa para mostrar solo las secciones que el usuario puede
/// abrir. Quien decide es la API, con el rol que va en el token.</param>
public sealed record LoginResultDto(string AccessToken, DateTimeOffset ExpiresAt, string Name, string Role);

public sealed class AuthService(
    IStaffUserRepository users, IPasswordHasher hasher, IAccessTokenIssuer tokens, PasswordAttempts attempts)
{
    // El largo máximo de un correo (y de su columna): uno más largo no puede ser de nadie.
    private const int MaximumEmailLength = 254;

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

        if (email.Length > MaximumEmailLength)
            throw new InvalidCredentialsException();

        var user = await users.GetByEmailAsync(email, cancellationToken);

        // Primero la contraseña, aunque el usuario no exista o esté desactivado: así todas las respuestas tardan lo mismo.
        var passwordMatches = VerifyPassword(user, email, command.Password);
        if (user is not { IsActive: true } || !passwordMatches)
            throw new InvalidCredentialsException();

        return OpenSession(user);
    }

    /// <summary>
    /// Cada persona cambia su propia contraseña (D-28). Se pide la actual: una sesión abierta en un computador
    /// compartido no basta para quedarse con la cuenta. Las demás sesiones se cierran, y la que hizo el cambio sigue
    /// con el token nuevo que se devuelve.
    /// </summary>
    public async Task<LoginResultDto> ChangePasswordAsync(
        Guid userId, ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await users.GetAsync(userId, cancellationToken)
            ?? throw new NotFoundException("El usuario no existe.");

        // Es un 400 y no un 401: la sesión es válida, y un 401 haría que el panel la cerrara.
        if (string.IsNullOrEmpty(command.CurrentPassword) || !VerifyPassword(user, user.Email, command.CurrentPassword))
            throw new DomainException("La contraseña actual no es correcta.");

        StaffUser.EnsureValidPassword(command.NewPassword);
        if (command.NewPassword == command.CurrentPassword)
            throw new DomainException("La contraseña nueva debe ser distinta de la actual.");

        user.ChangePasswordHash(hasher.Hash(command.NewPassword));
        await users.SaveChangesAsync(cancellationToken);
        return OpenSession(user);
    }

    /// <summary>
    /// El rol actual del usuario del token, o null si la sesión ya no vale: el usuario no existe, está desactivado
    /// (D-26) o cambió de contraseña después de abrirla (D-28). La API lo pregunta en cada petición: así esos cambios se
    /// notan de inmediato, no cuando vence el token.
    /// </summary>
    public async Task<StaffRole?> GetCurrentRoleAsync(
        Guid userId, int sessionVersion, CancellationToken cancellationToken)
    {
        var user = await users.GetAsync(userId, cancellationToken);
        return user is { IsActive: true } && user.SessionVersion == sessionVersion ? user.Role : null;
    }

    /// <summary>
    /// Revisa la contraseña con el límite de intentos (D-30). Se cuentan por usuario y no por el correo escrito, porque
    /// SQL Server toma por iguales correos que no lo son letra por letra. La clave incluye la versión de la sesión: si la
    /// contraseña cambia (por ejemplo, con el link de D-29), la cuenta vuelve a cero. Los correos sin usuario también se
    /// cuentan; si no, el límite revelaría cuáles tienen cuenta.
    /// </summary>
    private bool VerifyPassword(StaffUser? user, string email, string password)
    {
        var key = user is null ? email : $"{user.Id}:{user.SessionVersion}";
        attempts.Start(key);
        if (!hasher.Verify(user?.PasswordHash, password))
            return false;

        attempts.Clear(key);
        return true;
    }

    private LoginResultDto OpenSession(StaffUser user)
    {
        var token = tokens.Issue(user);
        return new LoginResultDto(token.Token, token.ExpiresAt, user.Name, user.Role.ToString());
    }
}
