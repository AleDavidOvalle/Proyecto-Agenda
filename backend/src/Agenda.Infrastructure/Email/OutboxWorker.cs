using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Email;

/// <summary>
/// Corre en segundo plano dentro de la API y revisa la bandeja de salida cada pocos segundos. Supone una sola
/// instancia de la API (D-06): con varias, dos podrían tomar el mismo correo y enviarlo dos veces.
/// </summary>
internal sealed class OutboxWorker(IServiceScopeFactory scopes, EmailOptions options, ILogger<OutboxWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.PollInterval);
        do
        {
            try
            {
                // Un scope por vuelta: el DbContext es de corta vida, como en una petición HTTP.
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Por ejemplo, si la base no está disponible: se reintenta en la siguiente vuelta.
                logger.LogError(ex, "Falló la revisión de la bandeja de salida.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
