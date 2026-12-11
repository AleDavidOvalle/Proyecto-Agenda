using System.Net.Mail;
using Agenda.Domain.Common;

namespace Agenda.Domain.Staff;

/// <summary>
/// Una persona del negocio que entra al panel (D-10). Los clientes no tienen cuenta: reservan sin iniciar sesión.
/// </summary>
public sealed class StaffUser : Entity
{
    public string Email { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>
    /// El hash de la contraseña, nunca la contraseña. El dominio no sabe cómo se calcula: lo hace Infrastructure
    /// y aquí solo llega el resultado.
    /// </summary>
    public string PasswordHash { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    /// <summary>Qué puede hacer en el panel (D-25).</summary>
    public StaffRole Role { get; private set; }

    private StaffUser() { } // Para EF Core.

    public static StaffUser Create(string email, string name, string passwordHash, StaffRole role)
    {
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("El usuario necesita un nombre.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("The password hash is required.", nameof(passwordHash));

        return new StaffUser
        {
            Email = NormalizeEmail(email),
            Name = name.Trim(),
            PasswordHash = passwordHash,
            IsActive = true,
            Role = role,
        };
    }

    /// <summary>
    /// El correo se guarda en minúsculas para que "Ana@Correo.com" y "ana@correo.com" sean el mismo usuario.
    /// El login normaliza igual el correo que escribe la persona antes de buscarlo.
    /// </summary>
    public static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !MailAddress.TryCreate(email.Trim(), out _))
            throw new DomainException("El correo no es válido.");

        return email.Trim().ToLowerInvariant();
    }

    // Nada se borra (regla 6): un usuario desactivado ya no puede iniciar sesión.
    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
