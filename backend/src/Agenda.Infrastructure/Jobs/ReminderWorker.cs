using Agenda.Application.Reminders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Agenda.Infrastructure.Jobs;

/// <summary>
/// Encola los recordatorios que ya tocan (D-16). Corre cada 5 minutos, así que el recordatorio sale entre 24 horas y
/// 23 horas 55 minutos antes de la cita; después lo envía el <see cref="OutboxWorker"/>.
/// </summary>
internal sealed class ReminderWorker(IServiceScopeFactory scopes, JobsOptions options, ILogger<ReminderWorker> logger)
    : PeriodicScopedWorker(scopes, options.ReminderInterval, logger)
{
    protected override Task RunOnceAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ReminderService>().QueueDueRemindersAsync(cancellationToken);
}
