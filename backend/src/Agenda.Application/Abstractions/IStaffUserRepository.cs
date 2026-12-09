using Agenda.Domain.Staff;

namespace Agenda.Application.Abstractions;

public interface IStaffUserRepository
{
    /// <summary>Busca por correo ya normalizado (ver <see cref="StaffUser.NormalizeEmail"/>).</summary>
    Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken);
}
