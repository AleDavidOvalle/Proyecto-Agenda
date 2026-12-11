using Agenda.Application.Abstractions;
using Agenda.Application.Common;
using Agenda.Domain.Appointments;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure.Persistence.Repositories;

internal sealed class AppointmentRepository(AgendaDbContext db) : IAppointmentRepository
{
    // Códigos de SQL Server para "fila duplicada en un índice único".
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    // Los bloques (OwnsMany) se cargan junto con la cita: son parte de ella.
    public Task<Appointment?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Appointments.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Appointment>> GetForEmployeeAsync(
        Guid employeeId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.Appointments
            .Where(a => a.EmployeeId == employeeId && a.StartUtc < toUtc && a.EndUtc > fromUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Appointment>> GetConfirmedForEmployeeFromAsync(
        Guid employeeId, DateTime fromUtc, CancellationToken cancellationToken) =>
        await db.Appointments
            .Where(a => a.EmployeeId == employeeId && a.Status == AppointmentStatus.Confirmed && a.StartUtc >= fromUtc)
            .OrderBy(a => a.StartUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Appointment>> GetBetweenAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken) =>
        await db.Appointments
            .Where(a => a.StartUtc < toUtc && a.EndUtc > fromUtc)
            .OrderBy(a => a.StartUtc)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Appointment>> GetDueForReminderAsync(
        DateTime nowUtc, int max, CancellationToken cancellationToken) =>
        await db.Appointments
            .Where(a => a.Status == AppointmentStatus.Confirmed
                        && a.ReminderDueUtc <= nowUtc
                        && a.ReminderQueuedUtc == null)
            .OrderBy(a => a.ReminderDueUtc)
            .Take(max)
            .ToListAsync(cancellationToken);

    public void Add(Appointment appointment) => db.Appointments.Add(appointment);

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // La versión de la cita ya no es la que se leyó: otro cambio se guardó primero (D-23).
            throw new ConcurrencyConflictException();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException
                                           { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            throw new SlotUnavailableException("Alguien acaba de reservar ese turno. Elige otro.");
        }
    }
}
