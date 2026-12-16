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

    /// <summary>
    /// Sube cada vez que cambia la contraseña (D-28). El token lleva la que había al iniciar sesión: si ya no coincide,
    /// esa sesión se abrió con una contraseña anterior y no vale.
    /// </summary>
    public int SessionVersion { get; private set; }

    /// <summary>La contraseña más corta que se acepta al crear un usuario o cambiarle la contraseña (D-26).</summary>
    public const int MinimumPasswordLength = 8;

    private StaffUser() { } // Para EF Core.

    public static StaffUser Create(string email, string name, string passwordHash, StaffRole role)
    {
        EnsureKnown(role);
        EnsureHash(passwordHash);

        return new StaffUser
        {
            Email = NormalizeEmail(email),
            Name = ValidName(name),
            PasswordHash = passwordHash,
            IsActive = true,
            Role = role,
        };
    }

    /// <summary>
    /// La regla de la contraseña, que se revisa antes de calcular el hash: después ya no se puede saber cómo era.
    /// </summary>
    public static void EnsureValidPassword(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinimumPasswordLength)
            throw new DomainException($"La contraseña debe tener al menos {MinimumPasswordLength} caracteres.");
    }

    /// <summary>El dueño cambia los datos de un usuario desde el panel (D-26).</summary>
    public void Update(string email, string name, StaffRole role)
    {
        EnsureKnown(role);
        Email = NormalizeEmail(email);
        Name = ValidName(name);
        Role = role;
    }

    /// <summary>Cambia la contraseña y cierra todas las sesiones abiertas con la anterior (D-28).</summary>
    public void ChangePasswordHash(string passwordHash)
    {
        EnsureHash(passwordHash);
        PasswordHash = passwordHash;
        SessionVersion++;
    }

    private static string ValidName(string name) =>
        string.IsNullOrWhiteSpace(name) ? throw new DomainException("El usuario necesita un nombre.") : name.Trim();

    private static void EnsureKnown(StaffRole role)
    {
        if (!Enum.IsDefined(role))
            throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown role.");
    }

    private static void EnsureHash(string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("The password hash is required.", nameof(passwordHash));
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
