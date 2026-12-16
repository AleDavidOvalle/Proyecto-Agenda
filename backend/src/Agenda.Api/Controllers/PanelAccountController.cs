using Agenda.Api.Auth;
using Agenda.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>La cuenta de quien tiene la sesión abierta, con cualquier rol (D-28).</summary>
[ApiController]
[Authorize]
[Route("api/panel/account")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
public sealed class PanelAccountController(AuthService auth) : ControllerBase
{
    /// <summary>
    /// Cambia la contraseña propia. 400 si la actual no es correcta o la nueva no es válida. Cierra las demás sesiones
    /// del usuario y devuelve un token nuevo para seguir en esta.
    /// </summary>
    [HttpPut("password")]
    [ProducesResponseType<LoginResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public Task<LoginResultDto> ChangePassword(ChangePasswordCommand command, CancellationToken cancellationToken) =>
        auth.ChangePasswordAsync(User.StaffUserId(), command, cancellationToken);
}
