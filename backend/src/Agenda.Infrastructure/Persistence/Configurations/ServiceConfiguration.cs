using Agenda.Domain.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> builder)
    {
        builder.ToTable("Services");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(100).IsRequired();
        builder.Property(s => s.Price).HasPrecision(10, 2);

        // D-27: concurrencia optimista. El panel manda la versión que leyó al editar; si alguien guardó en el medio, la
        // fila ya tiene otra y el UPDATE no actualiza nada.
        builder.Property<byte[]>(EntityVersions.Property).IsRowVersion();

        // La duración se guarda en minutos: un número es más claro que el tipo time de SQL Server.
        builder.Property(s => s.Duration)
            .HasColumnName("DurationMinutes")
            .HasConversion(duration => (int)duration.TotalMinutes, minutes => TimeSpan.FromMinutes(minutes));
    }
}
