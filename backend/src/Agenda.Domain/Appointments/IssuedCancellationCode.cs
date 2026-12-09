namespace Agenda.Domain.Appointments;

/// <summary>
/// Un código para cancelar que se envió en un correo (D-15, D-16): la confirmación y el recordatorio traen cada uno el
/// suyo, y los dos sirven. Solo se guarda el hash.
/// </summary>
public sealed class IssuedCancellationCode
{
    public string Hash { get; private set; } = string.Empty;

    public DateTime IssuedUtc { get; private set; }

    private IssuedCancellationCode() { } // Para EF Core.

    internal IssuedCancellationCode(string hash, DateTime issuedUtc)
    {
        Hash = hash;
        IssuedUtc = issuedUtc;
    }
}
