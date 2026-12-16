using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Application.Emails;
using Agenda.Domain.Common;
using Agenda.Domain.Staff;

namespace Agenda.Application.Auth;

public sealed record RequestPasswordResetCommand(string Email);

public sealed record ResetPasswordCommand(string Code, string NewPassword);

/// <summary>
/// Quien olvidó su contraseña la recupera con un link que le llega al correo (D-29), sin iniciar sesión.
/// </summary>
public sealed class PasswordRecoveryService(
    IStaffUserRepository users,
    IPasswordResetRepository resets,
    IPasswordHasher hasher,
    IEmailOutbox outbox,
    StaffEmails emails,
    TimeProvider clock)
{
    /// <summary>Cada cuánto se le envía un link al mismo usuario: nadie puede llenarle el buzón a otra persona.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Envía el link si el correo es de un usuario activo. Si no lo es, termina igual y sin avisar: la respuesta no debe
    /// servir para averiguar qué correos tienen cuenta, como en el login (D-10).
    /// </summary>
    public async Task RequestAsync(RequestPasswordResetCommand command, CancellationToken cancellationToken)
    {
        string email;
        try
        {
            email = StaffUser.NormalizeEmail(command.Email);
        }
        catch (DomainException)
        {
            return;
        }

        var user = await users.GetByEmailAsync(email, cancellationToken);
        if (user is not { IsActive: true })
            return;

        var now = clock.GetUtcNow().UtcDateTime;
        if (await resets.AnyRequestedAfterAsync(user.Id, now - MinimumInterval, cancellationToken))
            return;

        var (reset, code) = PasswordReset.Issue(user, now);
        resets.Add(reset);
        outbox.Enqueue(emails.PasswordRecovery(user, code));
        await users.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Pone la contraseña nueva y cierra las sesiones abiertas (D-28). Si el link no existe, venció o ya se usó, la
    /// respuesta es la misma.
    /// </summary>
    public async Task ResetAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var reset = await resets.GetByCodeHashAsync(LinkCode.Hash(command.Code), cancellationToken);
        var user = reset is null ? null : await users.GetAsync(reset.StaffUserId, cancellationToken);
        if (reset is null || user is null || !reset.IsValidFor(user, clock.GetUtcNow().UtcDateTime))
            throw new NotFoundException("Este link ya no sirve: venció o ya se usó. Pide uno nuevo.");

        StaffUser.EnsureValidPassword(command.NewPassword);
        user.ChangePasswordHash(hasher.Hash(command.NewPassword));

        // Si el mismo link se usa dos veces a la vez, la versión de la fila (D-27) deja pasar solo a uno.
        await users.SaveChangesAsync(cancellationToken);
    }
}
