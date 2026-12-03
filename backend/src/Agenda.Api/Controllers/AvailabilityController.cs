using Agenda.Application.Availability;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/availability")]
public sealed class AvailabilityController(AvailabilityQueries availability) : ControllerBase
{
    /// <summary>Los turnos libres de un servicio en un día (hora local del negocio).</summary>
    /// <param name="serviceId">El servicio.</param>
    /// <param name="date">El día, ej. 2026-12-07.</param>
    /// <param name="employeeId">Un empleado; si no se envía, se buscan turnos con cualquiera.</param>
    [HttpGet]
    public Task<IReadOnlyList<AvailableSlotDto>> Get(
        [FromQuery] Guid serviceId, [FromQuery] DateOnly date, [FromQuery] Guid? employeeId,
        CancellationToken cancellationToken) =>
        availability.GetAvailableSlotsAsync(serviceId, date, employeeId, cancellationToken);
}
