using Agenda.Application.Panel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>El panel del negocio: todo lo que está bajo /api/panel exige iniciar sesión.</summary>
[ApiController]
[Authorize]
[Route("api/panel/appointments")]
public sealed class PanelAppointmentsController(PanelQueries panel) : ControllerBase
{
    /// <summary>La agenda de un día (hora local del negocio), con los datos de contacto de cada cliente.</summary>
    /// <param name="date">El día, ej. 2026-12-07.</param>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PanelAppointmentDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<IReadOnlyList<PanelAppointmentDto>> GetDay([FromQuery] DateOnly date, CancellationToken cancellationToken) =>
        panel.GetDayAsync(date, cancellationToken);
}
