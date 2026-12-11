namespace Agenda.Application.Common;

/// <summary>
/// Otro cambio a la misma cita se guardó entre que se leyó y que se intentó guardar (D-23): por ejemplo, el cliente y
/// el negocio la cancelaron a la vez. El segundo cambio no se guarda; quien lo hizo vuelve a cargar la cita y ve cómo
/// quedó.
/// </summary>
public sealed class ConcurrencyConflictException(
    string message = "La cita acaba de cambiar. Vuelve a cargar la página para ver cómo quedó.")
    : Exception(message)
{
    /// <summary>
    /// El de la configuración (D-27): alguien guardó el mismo servicio, empleado o usuario después de que se abrió para
    /// editarlo.
    /// </summary>
    public const string ConfigurationChanged =
        "Alguien más guardó cambios aquí mientras editabas. Vuelve a cargar la página para ver cómo quedó y repite tu cambio.";
}
