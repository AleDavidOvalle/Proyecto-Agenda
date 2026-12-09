namespace Agenda.Infrastructure.Jobs;

/// <summary>Los procesos en segundo plano (sección "Jobs").</summary>
public sealed class JobsOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Si corren. Las pruebas los apagan y llaman a mano a lo que hacen.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Cada cuánto se revisa la bandeja de salida.</summary>
    public TimeSpan OutboxInterval { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Cada cuánto se buscan recordatorios por enviar.</summary>
    public TimeSpan ReminderInterval { get; init; } = TimeSpan.FromMinutes(5);
}
