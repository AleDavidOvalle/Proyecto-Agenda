using Agenda.Application.Abstractions;

namespace Agenda.IntegrationTests.Api;

/// <summary>
/// Una bandeja de salida para provocar una carrera a propósito. Los flujos que cambian una cita encolan su correo
/// después de leerla y antes de guardarla; la primera vez que se encola algo, esta bandeja ejecuta otro cambio
/// (<paramref name="meanwhile"/>) que se guarda primero, por otra conexión. Así la carrera que en producción es muy
/// improbable pasa siempre en la prueba (D-23).
/// </summary>
internal sealed class InterleavingOutbox(IEmailOutbox inner, Func<Task> meanwhile) : IEmailOutbox
{
    private Func<Task>? _meanwhile = meanwhile;

    public void Enqueue(EmailMessage message)
    {
        // Enqueue no es async. Task.Run evita que la espera bloquee el contexto de la prueba.
        var change = Interlocked.Exchange(ref _meanwhile, null);
        if (change is not null)
            Task.Run(change).GetAwaiter().GetResult();

        inner.Enqueue(message);
    }
}
