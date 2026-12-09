namespace Agenda.Infrastructure.Email;

/// <summary>La configuración del correo (sección "Email").</summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>El remitente, ej. "Agenda &lt;citas@agenda.local&gt;".</summary>
    public string From { get; init; } = "Agenda <citas@agenda.local>";

    public string SmtpHost { get; init; } = "localhost";

    public int SmtpPort { get; init; } = 1025;

    /// <summary>Cada cuánto se revisa la bandeja de salida.</summary>
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Después de tantos intentos fallidos, el correo se deja de intentar (queda en la tabla con su error).</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>Si corre el proceso que envía. Las pruebas lo apagan y lo llaman a mano.</summary>
    public bool OutboxWorkerEnabled { get; init; } = true;
}
