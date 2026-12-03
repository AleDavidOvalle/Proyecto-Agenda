namespace Agenda.Domain.Common;

public abstract class Entity
{
    // Versión 7: los Guid salen ordenados por fecha de creación, y eso mantiene ordenado el índice en SQL Server.
    public Guid Id { get; protected init; } = Guid.CreateVersion7();
}
