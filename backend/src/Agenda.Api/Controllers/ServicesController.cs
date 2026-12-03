using Agenda.Application.Catalog;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController]
[Route("api/services")]
public sealed class ServicesController(CatalogQueries catalog) : ControllerBase
{
    /// <summary>Los servicios que se pueden reservar.</summary>
    [HttpGet]
    public Task<IReadOnlyList<ServiceDto>> GetServices(CancellationToken cancellationToken) =>
        catalog.GetServicesAsync(cancellationToken);

    /// <summary>Los empleados que prestan el servicio.</summary>
    [HttpGet("{serviceId:guid}/employees")]
    public Task<IReadOnlyList<EmployeeDto>> GetEmployees(Guid serviceId, CancellationToken cancellationToken) =>
        catalog.GetEmployeesForServiceAsync(serviceId, cancellationToken);
}
