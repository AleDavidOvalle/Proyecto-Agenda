using Agenda.Application.Abstractions;
using Agenda.Domain.Staff;
using Microsoft.AspNetCore.Identity;

namespace Agenda.Infrastructure.Auth;

/// <summary>
/// Usa el hasher de ASP.NET Core Identity sin el resto de Identity (D-10): PBKDF2 con HMAC-SHA512, 100.000
/// iteraciones y una sal aleatoria por contraseña. La sal y los parámetros van dentro del mismo hash, así que dos
/// usuarios con la misma contraseña tienen hashes distintos.
/// </summary>
internal sealed class PasswordHasher : IPasswordHasher
{
    private readonly PasswordHasher<StaffUser> _hasher = new();

    // El hasher de Identity recibe el usuario por si otra implementación quisiera usarlo; la de por defecto lo ignora.
    private static readonly StaffUser NoUser = null!;

    public string Hash(string password) => _hasher.HashPassword(NoUser, password);

    public bool Verify(string passwordHash, string password) =>
        _hasher.VerifyHashedPassword(NoUser, passwordHash, password) != PasswordVerificationResult.Failed;
}
