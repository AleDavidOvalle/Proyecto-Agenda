using System.Net.Mail;
using Agenda.Domain.Common;

namespace Agenda.Domain.Appointments;

/// <summary>Los datos que deja el cliente al reservar (no tiene cuenta). Es un objeto de valor: inmutable y sin Id.</summary>
public sealed record Customer
{
    public string Name { get; }

    public string Email { get; }

    public string Phone { get; }

    public Customer(string name, string email, string phone)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("El nombre es obligatorio.");
        if (string.IsNullOrWhiteSpace(email) || !MailAddress.TryCreate(email.Trim(), out _))
            throw new DomainException("El correo no es válido.");
        if (string.IsNullOrWhiteSpace(phone))
            throw new DomainException("El teléfono es obligatorio.");

        Name = name.Trim();
        Email = email.Trim();
        Phone = phone.Trim();
    }
}
