using Agenda.Domain.Services;

namespace Agenda.Application.Abstractions;

public interface IServiceRepository
{
    Task<Service?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Service>> GetActiveAsync(CancellationToken cancellationToken);

    /// <summary>Los servicios con esos ids, activos o no.</summary>
    Task<IReadOnlyList<Service>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
