using Agenda.Domain.Employees;
using Agenda.Domain.Scheduling;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Name).HasMaxLength(100).IsRequired();

        // D-27: concurrencia optimista. El panel manda la versión que leyó al editar (nombre, servicios u horario, que están en la misma fila); si alguien guardó en el medio, la
        // fila ya tiene otra y el UPDATE no actualiza nada.
        builder.Property<byte[]>(EntityVersions.Property).IsRowVersion();

        // El horario es parte del empleado y nunca se consulta por separado: se guarda como JSON en su fila.
        builder.PrimitiveCollection(e => e.ServiceIds).HasField("_serviceIds");
        builder.PrimitiveCollection(e => e.DaysOff).HasField("_daysOff");

        builder.OwnsMany(e => e.WorkingHours, hours =>
        {
            hours.ToJson();
            hours.OwnsOne(h => h.Hours, MapTimeRange);
        });
        builder.OwnsMany(e => e.Breaks, breaks =>
        {
            breaks.ToJson();
            breaks.OwnsOne(b => b.Range, MapTimeRange);
        });
    }

    // TimeRange no tiene setters (es inmutable): hay que nombrar sus propiedades para que EF las guarde.
    private static void MapTimeRange<TOwner>(OwnedNavigationBuilder<TOwner, TimeRange> range) where TOwner : class
    {
        range.Property(r => r.Start);
        range.Property(r => r.End);
    }
}
