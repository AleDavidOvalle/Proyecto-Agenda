using Agenda.Application.Abstractions;
using Microsoft.AspNetCore.SignalR;

namespace Agenda.Api.Realtime;

/// <summary>
/// Avisa por SignalR a todos los paneles conectados. Todos son del mismo negocio (D-04) y todos iniciaron sesión
/// (el hub tiene [Authorize]), así que no hace falta separarlos en grupos.
/// </summary>
internal sealed class SignalRAgendaNotifier(
    IHubContext<AgendaHub, IAgendaClient> hub,
    ILogger<SignalRAgendaNotifier> logger) : IAgendaNotifier
{
    public async Task AgendaChangedAsync(DateOnly date, CancellationToken cancellationToken)
    {
        try
        {
            await hub.Clients.All.AgendaChanged(date);
        }
        catch (Exception ex)
        {
            // La cita ya está guardada: un aviso que no llega no debe convertir la reserva en un error 500.
            logger.LogWarning(ex, "No se pudo avisar al panel del cambio en la agenda del {Date}.", date);
        }
    }
}
