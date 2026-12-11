using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Agenda.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// El usuario del panel que hace la petición: el claim <c>sub</c> del token (D-10). Solo se llama en endpoints
    /// con <c>[Authorize]</c>, donde el token ya se validó; si aun así falta, es un error del servidor, no del cliente.
    /// </summary>
    public static Guid StaffUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id)
            ? id
            : throw new InvalidOperationException("The token has no valid 'sub' claim.");
}
