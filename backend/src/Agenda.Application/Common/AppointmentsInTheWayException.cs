namespace Agenda.Application.Common;

/// <summary>Una cita confirmada que impide un cambio de configuración, para que el negocio la cancele primero.</summary>
public sealed record AppointmentInTheWayDto(
    Guid Id, DateTimeOffset Start, DateTimeOffset End, string ServiceName, string CustomerName);

/// <summary>
/// El cambio dejaría citas confirmadas por fuera (D-21): por ejemplo, desactivar un empleado que tiene citas por
/// delante. La API responde 409 con la lista, y el negocio las cancela primero desde la agenda.
/// </summary>
public sealed class AppointmentsInTheWayException(string message, IReadOnlyList<AppointmentInTheWayDto> appointments)
    : Exception(message)
{
    public IReadOnlyList<AppointmentInTheWayDto> Appointments { get; } = appointments;
}
