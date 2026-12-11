using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Employees;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class EmployeeRepository(AgendaDbContext db) : IEmployeeRepository
{
    public Task<Employee?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Employees.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Employee>> GetActiveAsync(CancellationToken cancellationToken) =>
        await db.Employees.Where(e => e.IsActive).OrderBy(e => e.Name).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.Employees.OrderBy(e => e.Name).ToListAsync(cancellationToken);

    public void Add(Employee employee) => db.Employees.Add(employee);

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

    // ServiceIds se guarda como JSON; EF Core traduce el Contains a OPENJSON en SQL Server.
    public async Task<IReadOnlyList<Employee>> GetActiveOfferingAsync(Guid serviceId, CancellationToken cancellationToken) =>
        await db.Employees
            .Where(e => e.IsActive && e.ServiceIds.Contains(serviceId))
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Employee>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Employees.Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);
}
