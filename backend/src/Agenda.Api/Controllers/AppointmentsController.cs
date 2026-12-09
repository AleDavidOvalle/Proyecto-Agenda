using Agenda.Application.Booking;
using Agenda.Application.Cancellation;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public sealed class AppointmentsController(BookingService booking, CustomerCancellationService cancellation)
    : ControllerBase
{
    /// <summary>Reserva un turno. Responde 409 si el turno ya no está libre.</summary>
    [HttpPost]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Book(BookAppointmentCommand command, CancellationToken cancellationToken)
    {
        var appointment = await booking.BookAsync(command, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, appointment);
    }

    /// <summary>Los datos de una cita, con el código del link del correo. 404 si el link no es válido.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Get(Guid id, [FromQuery] string code, CancellationToken cancellationToken) =>
        cancellation.GetAsync(id, code, cancellationToken);

    /// <summary>
    /// El cliente cancela con el link de su correo, hasta 2 horas antes (400 si ya no se puede). Es un POST y no un
    /// GET: los programas de correo abren los links para revisarlos, y un GET cancelaría la cita sin que nadie lo pida.
    /// </summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType<AppointmentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<AppointmentDto> Cancel(Guid id, CancelAppointmentRequest request, CancellationToken cancellationToken) =>
        cancellation.CancelAsync(id, request.Code, cancellationToken);
}

public sealed record CancelAppointmentRequest(string Code);
