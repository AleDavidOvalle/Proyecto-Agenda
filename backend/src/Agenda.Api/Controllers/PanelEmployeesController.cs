using Agenda.Api.Auth;
using Agenda.Application.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>El negocio administra sus empleados y los servicios que presta cada uno (D-21). Nada se borra.</summary>
[ApiController]
[Authorize(Policy = PanelPolicies.OwnerOnly)] // Solo el dueño configura el negocio (D-25).
[Route("api/panel/employees")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class PanelEmployeesController(EmployeeAdministration administration) : ControllerBase
{
    /// <summary>Todos los empleados, también los inactivos.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AdminEmployeeDto>> GetAll(CancellationToken cancellationToken) =>
        administration.GetAllAsync(cancellationToken);

    [HttpPost]
    [ProducesResponseType<AdminEmployeeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminEmployeeDto>> Create(SaveEmployeeCommand command, CancellationToken cancellationToken)
    {
        var created = await administration.CreateAsync(command, cancellationToken);
        return Created($"/api/panel/employees/{created.Id}", created);
    }

    /// <summary>Cambia el nombre y los servicios que presta. Sus citas ya reservadas no cambian.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminEmployeeDto> Update(Guid id, SaveEmployeeCommand command, CancellationToken cancellationToken) =>
        administration.UpdateAsync(id, command, cancellationToken);

    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminEmployeeDto> Activate(Guid id, CancellationToken cancellationToken) =>
        administration.ActivateAsync(id, cancellationToken);

    /// <summary>Deja de recibir reservas. 409 con la lista si todavía tiene citas confirmadas por delante.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<AdminEmployeeDto> Deactivate(Guid id, CancellationToken cancellationToken) =>
        administration.DeactivateAsync(id, cancellationToken);
}
