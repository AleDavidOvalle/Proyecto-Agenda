namespace Agenda.Domain.Common;

/// <summary>Se lanza cuando una operación viola una regla de negocio. El mensaje lo puede ver el usuario.</summary>
public sealed class DomainException(string message) : Exception(message);
