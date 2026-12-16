using Agenda.Application.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth, PasswordRecoveryService recovery) : ControllerBase
{
    /// <summary>
    /// Inicia sesión en el panel. Devuelve el token que va en el encabezado Authorization: Bearer. Después de 5
    /// contraseñas equivocadas en 15 minutos responde 429, con la espera en Retry-After (D-30).
    /// </summary>
    [HttpPost("login")]
    [ProducesResponseType<LoginResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public Task<LoginResultDto> Login(LoginCommand command, CancellationToken cancellationToken) =>
        auth.LoginAsync(command, cancellationToken);

    /// <summary>
    /// Envía un link para recuperar la contraseña (D-29). Responde 204 exista o no el usuario, para no revelar qué
    /// correos tienen cuenta.
    /// </summary>
    [HttpPost("password-reset-request")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> RequestPasswordReset(
        RequestPasswordResetCommand command, CancellationToken cancellationToken)
    {
        await recovery.RequestAsync(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Pone una contraseña nueva con el código del link. 404 si el link venció, ya se usó o no existe.</summary>
    [HttpPost("password-reset")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        await recovery.ResetAsync(command, cancellationToken);
        return NoContent();
    }
}
