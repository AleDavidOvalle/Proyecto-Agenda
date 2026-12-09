namespace Agenda.Application.Abstractions;

/// <summary>
/// Avisa al panel que la agenda de un día cambió, para que la vuelva a pedir (D-13). La implementación (SignalR)
/// vive en la API.
/// </summary>
public interface IAgendaNotifier
{
    /// <summary>
    /// Es un aviso de mejor esfuerzo: no lanza excepciones. Si falla, la cita ya quedó guardada y la reserva no
    /// debe fallar por eso.
    /// </summary>
    Task AgendaChangedAsync(DateOnly date, CancellationToken cancellationToken);
}
