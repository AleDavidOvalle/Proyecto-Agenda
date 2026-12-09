using Agenda.Domain.Common;
using Agenda.Domain.Scheduling;

namespace Agenda.Domain.Services;

public sealed class Service : Entity
{
    public string Name { get; private set; } = string.Empty;

    public TimeSpan Duration { get; private set; }

    public decimal Price { get; private set; }

    public bool IsActive { get; private set; }

    private Service() { } // Para EF Core.

    public static Service Create(string name, TimeSpan duration, decimal price)
    {
        var service = new Service { IsActive = true };
        service.Update(name, duration, price);
        return service;
    }

    public void Update(string name, TimeSpan duration, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("El servicio necesita un nombre.");
        if (duration <= TimeSpan.Zero || !SlotGrid.IsAligned(duration))
            throw new DomainException("La duración debe ser de 15 minutos o un múltiplo de 15.");
        if (price < 0)
            throw new DomainException("El precio no puede ser negativo.");

        Name = name.Trim();
        Duration = duration;
        Price = price;
    }

    // Nada se borra (regla 6): un servicio inactivo deja de ofrecerse, pero sus citas pasadas siguen apuntando a él.
    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Un servicio inactivo no se puede reservar, aunque alguien todavía lo tenga en la página abierta.</summary>
    public void EnsureBookable()
    {
        if (!IsActive)
            throw new DomainException("Este servicio ya no está disponible.");
    }
}
