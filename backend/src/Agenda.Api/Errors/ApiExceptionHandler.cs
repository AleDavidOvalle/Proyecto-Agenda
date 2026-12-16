using System.Globalization;
using Agenda.Application.Common;
using Agenda.Domain.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Errors;

/// <summary>
/// Convierte las excepciones de las reglas de negocio en respuestas HTTP con el formato estándar ProblemDetails.
/// Así los controllers no tienen try/catch.
/// </summary>
internal sealed class ApiExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var status = exception switch
        {
            DomainException => StatusCodes.Status400BadRequest,
            InvalidCredentialsException => StatusCodes.Status401Unauthorized,
            NotFoundException => StatusCodes.Status404NotFound,
            SlotUnavailableException or AppointmentsInTheWayException or ConcurrencyConflictException
                or EmailInUseException => StatusCodes.Status409Conflict,
            TooManyAttemptsException => StatusCodes.Status429TooManyRequests,
            _ => (int?)null,
        };

        if (status is null)
            return false; // Error inesperado: lo maneja el comportamiento por defecto (500, sin detalles).

        var problem = new ProblemDetails { Status = status, Title = exception.Message };
        if (exception is AppointmentsInTheWayException inTheWay)
            problem.Extensions["appointments"] = inTheWay.Appointments; // Las citas que hay que cancelar primero.

        if (exception is TooManyAttemptsException tooMany)
            context.Response.Headers.RetryAfter =
                Math.Ceiling(tooMany.RetryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        context.Response.StatusCode = status.Value;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = problem,
            Exception = exception,
        });
    }
}
