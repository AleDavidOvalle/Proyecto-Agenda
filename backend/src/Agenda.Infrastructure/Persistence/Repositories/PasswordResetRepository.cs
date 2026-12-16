using Agenda.Application.Abstractions;
using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class PasswordResetRepository(AgendaDbContext db) : IPasswordResetRepository
{
    public void Add(PasswordReset reset) => db.PasswordResets.Add(reset);

    public Task<PasswordReset?> GetByCodeHashAsync(string codeHash, CancellationToken cancellationToken) =>
        db.PasswordResets.FirstOrDefaultAsync(r => r.CodeHash == codeHash, cancellationToken);

    public Task<bool> AnyRequestedAfterAsync(Guid staffUserId, DateTime utc, CancellationToken cancellationToken) =>
        db.PasswordResets.AnyAsync(r => r.StaffUserId == staffUserId && r.RequestedUtc > utc, cancellationToken);
}
