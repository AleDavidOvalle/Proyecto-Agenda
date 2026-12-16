using Agenda.Domain.Staff;

namespace Agenda.Application.Abstractions;

/// <summary>
/// Los links para recuperar la contraseña (D-29). Se guardan con <see cref="IStaffUserRepository.SaveChangesAsync"/>,
/// en la misma transacción que su correo.
/// </summary>
public interface IPasswordResetRepository
{
    void Add(PasswordReset reset);

    Task<PasswordReset?> GetByCodeHashAsync(string codeHash, CancellationToken cancellationToken);

    /// <summary>Si ese usuario pidió un link después de esa hora.</summary>
    Task<bool> AnyRequestedAfterAsync(Guid staffUserId, DateTime utc, CancellationToken cancellationToken);
}
