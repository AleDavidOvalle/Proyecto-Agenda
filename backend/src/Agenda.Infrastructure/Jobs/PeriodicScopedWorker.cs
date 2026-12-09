using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Jobs;

/// <summary>
/// Un proceso que corre en segundo plano dentro de la API y repite un trabajo cada cierto tiempo. Supone una sola
/// instancia de la API (D-06): con varias, dos podrían hacer el mismo trabajo a la vez.
/// </summary>
internal abstract class PeriodicScopedWorker(IServiceScopeFactory scopes, TimeSpan interval, ILogger logger)
    : BackgroundService
{
    /// <summary>Una vuelta del trabajo. Recibe un scope nuevo: el DbContext dura una vuelta, como en una petición HTTP.</summary>
    protected abstract Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await RunOnceAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Por ejemplo, si la base no está disponible: se reintenta en la siguiente vuelta.
                logger.LogError(ex, "Falló una vuelta de {Worker}.", GetType().Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
