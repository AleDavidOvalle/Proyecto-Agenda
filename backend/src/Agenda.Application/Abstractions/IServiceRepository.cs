using Agenda.Domain.Services;

namespace Agenda.Application.Abstractions;

public interface IServiceRepository
{
    Task<Service?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Service>> GetActiveAsync(CancellationToken cancellationToken);
}
