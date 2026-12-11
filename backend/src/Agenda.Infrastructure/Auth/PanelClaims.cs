namespace Agenda.Infrastructure.Auth;

/// <summary>Los claims propios del token del panel, además de los estándar (sub, email, name).</summary>
public static class PanelClaims
{
    /// <summary>El rol del usuario (D-25): "Owner" o "Staff".</summary>
    public const string Role = "role";
}
