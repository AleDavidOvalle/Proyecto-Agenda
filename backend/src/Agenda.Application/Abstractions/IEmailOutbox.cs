namespace Agenda.Application.Abstractions;

public sealed record EmailMessage(string To, string Subject, string Body);

/// <summary>
/// La bandeja de salida (D-14). Encolar no envía nada: el correo se guarda con el mismo SaveChanges que la cita, en
/// la misma transacción, y un proceso en segundo plano lo envía después. Si la cita no se guarda, el correo tampoco.
/// </summary>
public interface IEmailOutbox
{
    void Enqueue(EmailMessage message);
}
