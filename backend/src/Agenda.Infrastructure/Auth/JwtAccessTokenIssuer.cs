using System.Globalization;
using System.Security.Claims;
using Agenda.Application.Abstractions;
using Agenda.Domain.Staff;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Agenda.Infrastructure.Auth;

/// <summary>
/// Emite un JWT firmado con HMAC-SHA256. El token no está cifrado: cualquiera puede leer los claims, pero nadie
/// puede cambiarlos sin la clave, porque la firma dejaría de coincidir. Por eso no lleva datos sensibles.
/// </summary>
internal sealed class JwtAccessTokenIssuer(JwtOptions options, TimeProvider clock) : IAccessTokenIssuer
{
    private readonly SigningCredentials _credentials = new(options.CreateSigningKey(), SecurityAlgorithms.HmacSha256);
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(StaffUser user)
    {
        var now = clock.GetUtcNow();
        var expiresAt = now + options.Lifetime;

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = _credentials,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Email, user.Email),
                new Claim(JwtRegisteredClaimNames.Name, user.Name),
                new Claim(PanelClaims.Role, user.Role.ToString()),
                new Claim(PanelClaims.SessionVersion, user.SessionVersion.ToString(CultureInfo.InvariantCulture)),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            ]),
        });

        return new AccessToken(token, expiresAt);
    }
}
