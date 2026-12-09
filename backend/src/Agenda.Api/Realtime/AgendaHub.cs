using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Agenda.Api.Realtime;

/// <summary>Los mensajes que el servidor le manda al panel.</summary>
public interface IAgendaClient
{
    /// <summary>La agenda de ese día cambió: si el panel lo está mirando, la vuelve a pedir (D-13).</summary>
    Task AgendaChanged(DateOnly date);
}

/// <summary>
/// El canal en tiempo real del panel. Solo el servidor envía mensajes; el panel solo escucha. Exige el mismo JWT
/// que el resto del panel.
/// </summary>
[Authorize]
public sealed class AgendaHub : Hub<IAgendaClient>
{
    public const string Path = "/hubs/agenda";
}
