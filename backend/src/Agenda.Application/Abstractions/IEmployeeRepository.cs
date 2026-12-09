using Agenda.Domain.Employees;

namespace Agenda.Application.Abstractions;

public interface IEmployeeRepository
{
    Task<Employee?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Los empleados activos, ordenados por nombre.</summary>
    Task<IReadOnlyList<Employee>> GetActiveAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Employee>> GetActiveOfferingAsync(Guid serviceId, CancellationToken cancellationToken);

    /// <summary>Todos los empleados, activos e inactivos, ordenados por nombre (para el panel).</summary>
    Task<IReadOnlyList<Employee>> GetAllAsync(CancellationToken cancellationToken);

    void Add(Employee employee);

    Task SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>Los empleados con esos ids, activos o no.</summary>
    Task<IReadOnlyList<Employee>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
