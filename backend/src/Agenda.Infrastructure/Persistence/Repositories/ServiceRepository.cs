using Agenda.Application.Abstractions;
using Agenda.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class ServiceRepository(AgendaDbContext db) : IServiceRepository
{
    public Task<Service?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Services.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Service>> GetActiveAsync(CancellationToken cancellationToken) =>
        await db.Services.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Service>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Services.Where(s => ids.Contains(s.Id)).ToListAsync(cancellationToken);
}
