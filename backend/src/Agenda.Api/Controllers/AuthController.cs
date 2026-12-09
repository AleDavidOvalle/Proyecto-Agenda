using Agenda.Application.Auth;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Inicia sesión en el panel. Devuelve el token que va en el encabezado Authorization: Bearer.</summary>
    [HttpPost("login")]
    [ProducesResponseType<LoginResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<LoginResultDto> Login(LoginCommand command, CancellationToken cancellationToken) =>
        auth.LoginAsync(command, cancellationToken);
}
