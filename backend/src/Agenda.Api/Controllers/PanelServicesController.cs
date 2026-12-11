using Agenda.Api.Auth;
using Agenda.Application.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

/// <summary>El negocio administra sus servicios (D-21). Nada se borra: un servicio se desactiva.</summary>
[ApiController]
[Authorize(Policy = PanelPolicies.OwnerOnly)] // Solo el dueño configura el negocio (D-25).
[Route("api/panel/services")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
public sealed class PanelServicesController(ServiceAdministration administration) : ControllerBase
{
    /// <summary>Todos los servicios, también los inactivos.</summary>
    [HttpGet]
    public Task<IReadOnlyList<AdminServiceDto>> GetAll(CancellationToken cancellationToken) =>
        administration.GetAllAsync(cancellationToken);

    [HttpPost]
    [ProducesResponseType<AdminServiceDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminServiceDto>> Create(SaveServiceCommand command, CancellationToken cancellationToken)
    {
        var created = await administration.CreateAsync(command, cancellationToken);
        return Created($"/api/panel/services/{created.Id}", created);
    }

    /// <summary>Cambia nombre, duración y precio. Las citas ya reservadas no cambian.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminServiceDto> Update(Guid id, SaveServiceCommand command, CancellationToken cancellationToken) =>
        administration.UpdateAsync(id, command, cancellationToken);

    /// <summary>Vuelve a ofrecerse en la página pública.</summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminServiceDto> Activate(Guid id, CancellationToken cancellationToken) =>
        administration.SetActiveAsync(id, active: true, cancellationToken);

    /// <summary>Deja de ofrecerse; las citas ya reservadas siguen igual.</summary>
    [HttpPost("{id:guid}/deactivate")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AdminServiceDto> Deactivate(Guid id, CancellationToken cancellationToken) =>
        administration.SetActiveAsync(id, active: false, cancellationToken);
}
