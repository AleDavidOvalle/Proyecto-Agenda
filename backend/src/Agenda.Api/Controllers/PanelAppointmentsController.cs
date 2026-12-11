using Agenda.Api.Auth;
using Agenda.Application.Panel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>
/// El negocio cambia el estado de una cita (D-20): una acción por endpoint, y cada una llama a su regla de la entidad.
/// 400 si la cita ya no está confirmada o, para atendida y no asistió, si todavía no ha empezado.
/// </summary>
[ApiController]
[Authorize]
[Route("api/panel/appointments/{id:guid}")]
[ProducesResponseType(StatusCodes.Status204NoContent)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class PanelAppointmentsController(PanelAppointmentActions actions) : ControllerBase
{
    /// <summary>El cliente vino.</summary>
    [HttpPost("attended")]
    public async Task<IActionResult> MarkAttended(Guid id, CancellationToken cancellationToken)
    {
        await actions.MarkAttendedAsync(id, User.StaffUserId(), cancellationToken);
        return NoContent();
    }

    /// <summary>El cliente no vino: el turno sigue ocupado, porque ya pasó.</summary>
    [HttpPost("no-show")]
    public async Task<IActionResult> MarkNoShow(Guid id, CancellationToken cancellationToken)
    {
        await actions.MarkNoShowAsync(id, User.StaffUserId(), cancellationToken);
        return NoContent();
    }

    /// <summary>El negocio cancela: el turno queda libre y al cliente le llega un correo.</summary>
    [HttpPost("cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        await actions.CancelAsync(id, User.StaffUserId(), cancellationToken);
        return NoContent();
    }
}
