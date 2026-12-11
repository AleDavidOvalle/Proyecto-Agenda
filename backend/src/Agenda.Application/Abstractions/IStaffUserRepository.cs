using Agenda.Domain.Staff;

namespace Agenda.Application.Abstractions;

public interface IStaffUserRepository
{
    /// <summary>Busca por correo ya normalizado (ver <see cref="StaffUser.NormalizeEmail"/>).</summary>
    Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);

    /// <summary>Los usuarios con esos ids, activos o no.</summary>
    Task<IReadOnlyList<StaffUser>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
}
