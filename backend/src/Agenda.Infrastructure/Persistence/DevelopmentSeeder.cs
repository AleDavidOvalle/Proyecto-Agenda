using Agenda.Application.Abstractions;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Infrastructure.Persistence;

/// <summary>
/// Solo en desarrollo: aplica las migraciones y crea lo que falte de una barbería de ejemplo (servicios, empleados
/// y el usuario del panel). Cada parte se revisa por separado, para que una base que ya tenía la barbería reciba
/// también el usuario.
/// </summary>
public static class DevelopmentSeeder
{
    public const string AdminEmail = "admin@barberia.com";
    public const string AdminPassword = "Agenda2026!";

    public static async Task SeedDevelopmentDataAsync(this IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AgendaDbContext>();

        await db.Database.MigrateAsync();

        if (!await db.Services.AnyAsync())
            SeedBarbershop(db);

        if (!await db.StaffUsers.AnyAsync())
        {
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Add(StaffUser.Create(AdminEmail, "Administrador", hasher.Hash(AdminPassword)));
        }

        await db.SaveChangesAsync();
    }

    private static void SeedBarbershop(AgendaDbContext db)
    {
        var haircut = Service.Create("Corte de cabello", TimeSpan.FromMinutes(30), 25_000m);
        var haircutAndBeard = Service.Create("Corte y barba", TimeSpan.FromMinutes(45), 40_000m);
        var beard = Service.Create("Arreglo de barba", TimeSpan.FromMinutes(15), 15_000m);

        var laura = Employee.Create("Laura Gómez");
        laura.AssignService(haircut.Id);
        laura.AssignService(haircutAndBeard.Id);

        var pedro = Employee.Create("Pedro Ruiz");
        pedro.AssignService(haircut.Id);
        pedro.AssignService(haircutAndBeard.Id);
        pedro.AssignService(beard.Id);

        foreach (var employee in new[] { laura, pedro })
        {
            // Lunes a viernes de 9:00 a 18:00 con almuerzo de 12:00 a 13:00; sábados de 9:00 a 14:00.
            foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            {
                employee.SetWorkingHours(day, new TimeOnly(9, 0), new TimeOnly(18, 0));
                employee.AddBreak(day, new TimeOnly(12, 0), new TimeOnly(13, 0));
            }

            employee.SetWorkingHours(DayOfWeek.Saturday, new TimeOnly(9, 0), new TimeOnly(14, 0));
        }

        db.AddRange(haircut, haircutAndBeard, beard, laura, pedro);
    }
}
