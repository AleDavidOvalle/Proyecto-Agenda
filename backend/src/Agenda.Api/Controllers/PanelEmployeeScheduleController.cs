using Agenda.Api.Auth;
using Agenda.Application.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>
/// El horario semanal de un empleado y sus días libres (D-21). Un cambio que deja citas confirmadas por fuera responde
/// 409 con la lista, para cancelarlas primero.
/// </summary>
[ApiController]
[Authorize(Policy = PanelPolicies.OwnerOnly)] // Solo el dueño configura el negocio (D-25).
[Route("api/panel/employees/{employeeId:guid}")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class PanelEmployeeScheduleController(EmployeeScheduleAdministration administration) : ControllerBase
{
    [HttpGet("schedule")]
    public Task<EmployeeScheduleDto> Get(Guid employeeId, CancellationToken cancellationToken) =>
        administration.GetAsync(employeeId, cancellationToken);

    /// <summary>Reemplaza la semana completa: los días que no vienen quedan sin horario.</summary>
    [HttpPut("schedule")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<EmployeeScheduleDto> Save(Guid employeeId, SaveScheduleCommand command, CancellationToken cancellationToken) =>
        administration.SaveAsync(employeeId, command, cancellationToken);

    [HttpPost("days-off/{date}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<EmployeeScheduleDto> AddDayOff(Guid employeeId, DateOnly date, CancellationToken cancellationToken) =>
        administration.AddDayOffAsync(employeeId, date, cancellationToken);

    [HttpDelete("days-off/{date}")]
    public Task<EmployeeScheduleDto> RemoveDayOff(Guid employeeId, DateOnly date, CancellationToken cancellationToken) =>
        administration.RemoveDayOffAsync(employeeId, date, cancellationToken);
}
