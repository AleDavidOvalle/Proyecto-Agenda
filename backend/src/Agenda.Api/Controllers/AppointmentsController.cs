using Agenda.Application.Booking;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/appointments")]
public sealed class AppointmentsController(BookingService booking) : ControllerBase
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
}
