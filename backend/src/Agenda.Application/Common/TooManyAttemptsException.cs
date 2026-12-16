namespace Agenda.Application.Common;

/// <summary>
/// Demasiadas contraseñas equivocadas seguidas (D-30). Hasta que pase la espera no se revisa ninguna, ni la correcta.
/// </summary>
public sealed class TooManyAttemptsException(TimeSpan retryAfter) : Exception(MessageFor(retryAfter))
{
    public TimeSpan RetryAfter { get; } = retryAfter;

    private static string MessageFor(TimeSpan wait)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes));
        return $"Demasiados intentos fallidos. Vuelve a intentarlo en {minutes} {(minutes == 1 ? "minuto" : "minutos")}.";
    }
}
