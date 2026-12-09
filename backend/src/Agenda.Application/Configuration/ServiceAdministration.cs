using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Services;

namespace Agenda.Application.Configuration;

/// <summary>Un servicio como lo ve el panel: a diferencia de la página pública, también aparecen los inactivos.</summary>
public sealed record AdminServiceDto(Guid Id, string Name, int DurationMinutes, decimal Price, bool IsActive);

/// <param name="DurationMinutes">15 o un múltiplo de 15 (D-05).</param>
public sealed record SaveServiceCommand(string Name, int DurationMinutes, decimal Price);

/// <summary>
/// El negocio administra sus servicios desde el panel (D-21). Las reglas (nombre, duración en bloques de 15 minutos,
/// precio no negativo) están en la entidad. Cambiar la duración o el precio, o desactivar un servicio, no toca las
/// citas ya reservadas: cada cita guarda su propio horario. Nada se borra (regla 6): un servicio se desactiva.
/// </summary>
public sealed class ServiceAdministration(IServiceRepository services)
{
    public async Task<IReadOnlyList<AdminServiceDto>> GetAllAsync(CancellationToken cancellationToken) =>
        (await services.GetAllAsync(cancellationToken)).Select(ToDto).ToList();

    public async Task<AdminServiceDto> CreateAsync(SaveServiceCommand command, CancellationToken cancellationToken)
    {
        var service = Service.Create(command.Name, TimeSpan.FromMinutes(command.DurationMinutes), command.Price);
        services.Add(service);
        await services.SaveChangesAsync(cancellationToken);
        return ToDto(service);
    }

    public async Task<AdminServiceDto> UpdateAsync(Guid id, SaveServiceCommand command, CancellationToken cancellationToken)
    {
        var service = await FindAsync(id, cancellationToken);
        service.Update(command.Name, TimeSpan.FromMinutes(command.DurationMinutes), command.Price);
        await services.SaveChangesAsync(cancellationToken);
        return ToDto(service);
    }

    public async Task<AdminServiceDto> SetActiveAsync(Guid id, bool active, CancellationToken cancellationToken)
    {
        var service = await FindAsync(id, cancellationToken);
        if (active)
            service.Activate();
        else
            service.Deactivate();
        await services.SaveChangesAsync(cancellationToken);
        return ToDto(service);
    }

    private async Task<Service> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await services.GetAsync(id, cancellationToken) ?? throw new NotFoundException("El servicio no existe.");

    private static AdminServiceDto ToDto(Service s) =>
        new(s.Id, s.Name, (int)s.Duration.TotalMinutes, s.Price, s.IsActive);
}
