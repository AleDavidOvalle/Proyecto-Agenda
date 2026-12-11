using Agenda.Application.Abstractions;
using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class StaffUserRepository(AgendaDbContext db) : IStaffUserRepository
{
    public Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.StaffUsers.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

    public async Task<IReadOnlyList<StaffUser>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.StaffUsers.Where(u => ids.Contains(u.Id)).ToListAsync(cancellationToken);
}
