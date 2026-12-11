namespace Agenda.Api.Auth;

/// <summary>Las políticas de autorización del panel (D-25). Sin política, [Authorize] deja entrar a cualquier rol.</summary>
public static class PanelPolicies
{
    /// <summary>Solo el dueño: la configuración del negocio.</summary>
    public const string OwnerOnly = "OwnerOnly";
}
