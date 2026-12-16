using Agenda.Application.Common;

namespace Agenda.Application.Auth;

/// <summary>
/// Limita las contraseñas equivocadas (D-30): 5 por usuario cada 15 minutos. Vive en memoria, así que supone una sola
/// instancia de la API (como D-14) y se reinicia con ella.
/// </summary>
public sealed class PasswordAttempts(TimeProvider clock)
{
    public const int Limit = 5;

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (int Count, DateTimeOffset EndsAt)> _attempts = [];
    private DateTimeOffset _nextCleanup = DateTimeOffset.MinValue;

    /// <summary>
    /// Cuenta un intento <b>antes</b> de revisar la contraseña. Si se contara después, muchos intentos enviados a la vez
    /// pasarían todos antes de que fallara el primero.
    /// </summary>
    /// <exception cref="TooManyAttemptsException">Ya se usaron los intentos de esta ventana.</exception>
    public void Start(string key)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            RemoveExpired(now);
            var current = _attempts.TryGetValue(key, out var found) && now < found.EndsAt
                ? found
                : (Count: 0, EndsAt: now + Window);
            if (current.Count >= Limit)
                throw new TooManyAttemptsException(current.EndsAt - now);

            _attempts[key] = (current.Count + 1, current.EndsAt);
        }
    }

    /// <summary>La contraseña era correcta: los errores anteriores ya no cuentan.</summary>
    public void Clear(string key)
    {
        lock (_lock)
            _attempts.Remove(key);
    }

    // Una vez por ventana basta para que los correos inventados no se queden en memoria para siempre.
    private void RemoveExpired(DateTimeOffset now)
    {
        if (now < _nextCleanup)
            return;

        _nextCleanup = now + Window;
        foreach (var expired in _attempts.Where(a => a.Value.EndsAt <= now).Select(a => a.Key).ToList())
            _attempts.Remove(expired);
    }
}
