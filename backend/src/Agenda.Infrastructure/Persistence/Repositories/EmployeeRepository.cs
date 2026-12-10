using Agenda.Application.Abstractions;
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

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    // ServiceIds se guarda como JSON; EF Core traduce el Contains a OPENJSON en SQL Server.
    public async Task<IReadOnlyList<Employee>> GetActiveOfferingAsync(Guid serviceId, CancellationToken cancellationToken) =>
        await db.Employees
            .Where(e => e.IsActive && e.ServiceIds.Contains(serviceId))
            .OrderBy(e => e.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Employee>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.Employees.Where(e => ids.Contains(e.Id)).ToListAsync(cancellationToken);
}
