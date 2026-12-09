using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Agenda.Infrastructure.Auth;

/// <summary>
/// La configuración del JWT (sección "Jwt"). Quien emite el token y quien lo valida usan estos mismos valores,
/// por eso los parámetros de validación también salen de aquí.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    // HMAC-SHA256 necesita una clave de al menos 256 bits.
    private const int MinimumKeyBytes = 32;

    public string Issuer { get; init; } = string.Empty;

    public string Audience { get; init; } = string.Empty;

    /// <summary>La clave secreta con la que se firman los tokens. Nunca va en appsettings.json de producción.</summary>
    public string SigningKey { get; init; } = string.Empty;

    /// <summary>D-10: una jornada de trabajo. No hay refresh token: al vencer, se vuelve a iniciar sesión.</summary>
    public TimeSpan Lifetime { get; init; } = TimeSpan.FromHours(8);

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    public TokenValidationParameters CreateValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = CreateSigningKey(),
        ValidateLifetime = true,
        // Por defecto se toleran 5 minutos de diferencia entre relojes; un minuto basta.
        ClockSkew = TimeSpan.FromMinutes(1),
    };

    /// <summary>Falla al arrancar la API si falta algo, en vez de fallar en el primer login.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer) || string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Faltan Jwt:Issuer o Jwt:Audience en la configuración.");
        if (Encoding.UTF8.GetByteCount(SigningKey) < MinimumKeyBytes)
            throw new InvalidOperationException($"Jwt:SigningKey debe tener al menos {MinimumKeyBytes} bytes.");
        if (Lifetime <= TimeSpan.Zero)
            throw new InvalidOperationException("Jwt:Lifetime debe ser mayor que cero.");
    }
}
