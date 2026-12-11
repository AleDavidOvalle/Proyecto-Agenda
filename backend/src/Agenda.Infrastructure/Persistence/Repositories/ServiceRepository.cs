using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Services;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class ServiceRepository(AgendaDbContext db) : IServiceRepository
{
    public Task<Service?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Services.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Service>> GetActiveAsync(CancellationToken cancellationToken) =>
        await db.Services.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Service>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Services.OrderBy(s => s.Name).ToListAsync(cancellationToken);

    public void Add(Service service) => db.Services.Add(service);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // La versión que mandó el panel ya no es la de la fila: alguien guardó primero (D-27).
            throw new ConcurrencyConflictException(ConcurrencyConflictException.ConfigurationChanged);
        }
    }

    public async Task<IReadOnlyList<Service>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Services.Where(s => ids.Contains(s.Id)).ToListAsync(cancellationToken);
}
