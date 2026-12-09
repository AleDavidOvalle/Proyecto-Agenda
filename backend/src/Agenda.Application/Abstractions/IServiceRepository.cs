using Agenda.Domain.Services;

namespace Agenda.Application.Abstractions;

public interface IServiceRepository
{
    Task<Service?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Service>> GetActiveAsync(CancellationToken cancellationToken);

    /// <summary>Todos los servicios, activos e inactivos, ordenados por nombre (para el panel).</summary>
    Task<IReadOnlyList<Service>> GetAllAsync(CancellationToken cancellationToken);

    void Add(Service service);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Los servicios con esos ids, activos o no.</summary>
    Task<IReadOnlyList<Service>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
