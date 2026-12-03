namespace Agenda.Application.Common;

/// <summary>El turno pedido no está libre, o alguien lo reservó un instante antes.</summary>
public sealed class SlotUnavailableException(string message = "Ese turno ya no está disponible. Elige otro.")
    : Exception(message);
