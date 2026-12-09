using Agenda.Infrastructure.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Jobs;

/// <summary>Envía los correos de la bandeja de salida (D-14).</summary>
internal sealed class OutboxWorker(IServiceScopeFactory scopes, JobsOptions options, ILogger<OutboxWorker> logger)
    : PeriodicScopedWorker(scopes, options.OutboxInterval, logger)
{
    protected override Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<OutboxProcessor>().ProcessPendingAsync(cancellationToken);
}
