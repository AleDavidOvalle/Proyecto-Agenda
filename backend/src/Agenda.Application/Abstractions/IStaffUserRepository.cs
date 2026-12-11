using Agenda.Domain.Staff;

namespace Agenda.Application.Abstractions;

public interface IStaffUserRepository
{
    /// <summary>Busca por correo ya normalizado (ver <see cref="StaffUser.NormalizeEmail"/>).</summary>
    Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>Los usuarios con esos ids, activos o no.</summary>
    Task<IReadOnlyList<StaffUser>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<StaffUser?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Todos los usuarios, activos o no, ordenados por nombre.</summary>
    Task<IReadOnlyList<StaffUser>> GetAllAsync(CancellationToken cancellationToken);

    void Add(StaffUser user);

    /// <summary>
    /// Guarda los cambios. Si otro usuario ya tiene el correo (por ejemplo, se crearon dos a la vez), lo rechaza el
    /// índice único y se lanza <see cref="Common.EmailInUseException"/>.
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken);
}
