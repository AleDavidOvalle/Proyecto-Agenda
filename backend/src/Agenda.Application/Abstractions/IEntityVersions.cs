using Agenda.Domain.Common;

namespace Agenda.Application.Abstractions;

/// <summary>
/// La versión de una fila (D-27): cambia cada vez que se guarda. El panel la recibe al leer un servicio, un empleado o
/// un usuario y la devuelve al editarlo; si alguien guardó en el medio, la base rechaza el cambio. Para Application es
/// un texto opaco: no sabe cómo se calcula.
/// </summary>
public interface IEntityVersions
{
    /// <summary>La versión que tiene ahora (después de guardar, la nueva).</summary>
    string Of(Entity entity);

    /// <summary>
    /// El cambio que se va a guardar parte de esta versión: si en la base ya hay otra, guardar lanza
    /// <see cref="Common.ConcurrencyConflictException"/>. Sin versión, 400: el cliente tiene que mandar la que leyó.
    /// </summary>
    void Expect(Entity entity, string? version);
}
