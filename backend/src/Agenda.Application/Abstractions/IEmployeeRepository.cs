using Agenda.Domain.Employees;

namespace Agenda.Application.Abstractions;

public interface IEmployeeRepository
{
    Task<Employee?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Employee>> GetActiveOfferingAsync(Guid serviceId, CancellationToken cancellationToken);
}
