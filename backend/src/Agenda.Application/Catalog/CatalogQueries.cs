using Agenda.Application.Abstractions;
using Agenda.Application.Common;

namespace Agenda.Application.Catalog;

public sealed record ServiceDto(Guid Id, string Name, int DurationMinutes, decimal Price);

public sealed record EmployeeDto(Guid Id, string Name);

public sealed class CatalogQueries(IServiceRepository services, IEmployeeRepository employees)
{
    public async Task<IReadOnlyList<ServiceDto>> GetServicesAsync(CancellationToken cancellationToken)
    {
        var active = await services.GetActiveAsync(cancellationToken);
        return active.Select(s => new ServiceDto(s.Id, s.Name, (int)s.Duration.TotalMinutes, s.Price)).ToList();
    }

    public async Task<IReadOnlyList<EmployeeDto>> GetEmployeesForServiceAsync(Guid serviceId, CancellationToken cancellationToken)
    {
        _ = await services.GetAsync(serviceId, cancellationToken)
            ?? throw new NotFoundException("El servicio no existe.");

        var offering = await employees.GetActiveOfferingAsync(serviceId, cancellationToken);
        return offering.Select(e => new EmployeeDto(e.Id, e.Name)).ToList();
    }
}
