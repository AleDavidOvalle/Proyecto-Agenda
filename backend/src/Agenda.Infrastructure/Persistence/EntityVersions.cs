using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Common;

namespace Agenda.Infrastructure.Persistence;

/// <summary>
/// La versión es la columna <c>rowversion</c> de la fila (una propiedad oculta de EF, D-23 y D-27), y viaja en base64.
/// Esperar una versión es ponerla como valor original: EF la usa en el WHERE del UPDATE, así que la comparación la hace
/// SQL Server, al guardar, y también cubre a quien guarde entre la lectura y el guardado de esta petición.
/// </summary>
internal sealed class EntityVersions(AgendaDbContext db) : IEntityVersions
{
    public const string Property = "Version";

    public string Of(Entity entity) =>
        Convert.ToBase64String(db.Entry(entity).Property<byte[]>(Property).CurrentValue ?? []);

    public void Expect(Entity entity, string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            throw new DomainException("Falta la versión de lo que se está editando. Vuelve a cargar la página.");

        byte[] expected;
        try
        {
            expected = Convert.FromBase64String(version);
        }
        catch (FormatException)
        {
            // Una versión que no es de la base no puede coincidir con la que hay: es lo mismo que un cambio de otro.
            throw new ConcurrencyConflictException(ConcurrencyConflictException.ConfigurationChanged);
        }

        db.Entry(entity).Property<byte[]>(Property).OriginalValue = expected;
    }
}
