using Agenda.Domain.Common;

namespace Agenda.Domain.Staff;

/// <summary>
/// Un link para recuperar la contraseña que se envió por correo (D-29). Nunca cambia ni se borra: deja de valer cuando
/// vence, o cuando la contraseña del usuario cambia por cualquier camino, incluido este mismo link.
/// </summary>
public sealed class PasswordReset : Entity
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    public Guid StaffUserId { get; private set; }

    /// <summary>Solo se guarda el hash del código, como en los links para cancelar (D-15).</summary>
    public string CodeHash { get; private set; } = string.Empty;

    /// <summary>
    /// La <see cref="StaffUser.SessionVersion"/> al pedir el link. Sube con cada cambio de contraseña (D-28), así que
    /// eso basta para que el link sirva una sola vez.
    /// </summary>
    public int SessionVersion { get; private set; }

    public DateTime RequestedUtc { get; private set; }

    public DateTime ExpiresUtc { get; private set; }

    private PasswordReset() { } // Para EF Core.

    /// <summary>Devuelve también el código, que solo va en el correo: después ya no se puede recuperar.</summary>
    public static (PasswordReset Reset, string Code) Issue(StaffUser user, DateTime nowUtc)
    {
        var code = LinkCode.Generate();
        var reset = new PasswordReset
        {
            StaffUserId = user.Id,
            CodeHash = LinkCode.Hash(code),
            SessionVersion = user.SessionVersion,
            RequestedUtc = nowUtc,
            ExpiresUtc = nowUtc + Lifetime,
        };
        return (reset, code);
    }

    public bool IsValidFor(StaffUser user, DateTime nowUtc) =>
        user.Id == StaffUserId && user.IsActive && user.SessionVersion == SessionVersion && nowUtc < ExpiresUtc;
}
