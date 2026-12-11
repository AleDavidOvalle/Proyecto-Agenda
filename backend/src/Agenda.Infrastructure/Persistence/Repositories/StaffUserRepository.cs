using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Staff;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class StaffUserRepository(AgendaDbContext db) : IStaffUserRepository
{
    // Códigos de SQL Server para "fila duplicada en un índice único".
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public Task<StaffUser?> GetByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        db.StaffUsers.FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

    public async Task<IReadOnlyList<StaffUser>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken) =>
        await db.StaffUsers.Where(u => ids.Contains(u.Id)).ToListAsync(cancellationToken);

    public Task<StaffUser?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.StaffUsers.FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<IReadOnlyList<StaffUser>> GetAllAsync(CancellationToken cancellationToken) =>
        await db.StaffUsers.OrderBy(u => u.Name).ToListAsync(cancellationToken);

    public void Add(StaffUser user) => db.StaffUsers.Add(user);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // La versión que mandó el panel ya no es la de la fila: alguien guardó primero (D-27).
            throw new ConcurrencyConflictException(ConcurrencyConflictException.ConfigurationChanged);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException
                                           { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            throw new EmailInUseException(); // El único índice único de StaffUsers es el del correo.
        }
    }
}
