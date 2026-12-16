using Agenda.Api.Auth;
using Agenda.Application.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>
/// El dueño administra los usuarios del panel (D-26). Nada se borra: un usuario se desactiva. 409 si el correo ya es de
/// otro usuario; 400 si alguien intenta desactivarse o cambiarse el rol a sí mismo.
/// </summary>
[ApiController]
[Authorize(Policy = PanelPolicies.OwnerOnly)]
[Route("api/panel/users")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class PanelUsersController(StaffUserAdministration administration) : ControllerBase
{
    /// <summary>Todos los usuarios, también los inactivos.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AdminUserDto>> GetAll(CancellationToken cancellationToken) =>
        administration.GetAllAsync(User.StaffUserId(), cancellationToken);

    /// <summary>Crea un usuario con una contraseña inicial, que el dueño le pasa a la persona.</summary>
    [HttpPost]
    [ProducesResponseType<AdminUserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminUserDto>> Create(CreateUserCommand command, CancellationToken cancellationToken)
    {
        var created = await administration.CreateAsync(command, User.StaffUserId(), cancellationToken);
        return Created($"/api/panel/users/{created.Id}", created);
    }

    /// <summary>Cambia nombre, correo y rol. El cambio de rol vale desde la siguiente petición de ese usuario.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminUserDto> Update(Guid id, UpdateUserCommand command, CancellationToken cancellationToken) =>
        administration.UpdateAsync(id, command, User.StaffUserId(), cancellationToken);

    /// <summary>
    /// Le pone una contraseña nueva a otro usuario (por ejemplo, si la olvidó) y cierra sus sesiones. 400 si es el
    /// propio: para eso está <c>PUT /api/panel/account/password</c>, que pide la actual (D-28).
    /// </summary>
    [HttpPut("{id:guid}/password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetPassword(Guid id, SetPasswordCommand command, CancellationToken cancellationToken)
    {
        await administration.SetPasswordAsync(id, command, User.StaffUserId(), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminUserDto> Activate(Guid id, CancellationToken cancellationToken) =>
        administration.SetActiveAsync(id, active: true, User.StaffUserId(), cancellationToken);

    /// <summary>Ya no puede iniciar sesión, y la sesión que tenga abierta deja de servir de inmediato.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminUserDto> Deactivate(Guid id, CancellationToken cancellationToken) =>
        administration.SetActiveAsync(id, active: false, User.StaffUserId(), cancellationToken);
}
