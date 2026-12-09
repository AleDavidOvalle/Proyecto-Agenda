using Agenda.Application.Panel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>El panel del negocio: todo lo que está bajo /api/panel exige iniciar sesión.</summary>
[ApiController]
[Authorize]
[Route("api/panel/agenda")]
public sealed class PanelAgendaController(PanelQueries panel) : ControllerBase
{
    /// <summary>
    /// La agenda de un día (hora local del negocio): los empleados con su horario de ese día y las citas, con los
    /// datos de contacto de cada cliente.
    /// </summary>
    /// <param name="date">El día, ej. 2026-12-07.</param>
    [HttpGet]
    [ProducesResponseType<PanelDayDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<PanelDayDto> GetDay([FromQuery] DateOnly date, CancellationToken cancellationToken) =>
        panel.GetDayAsync(date, cancellationToken);
}
