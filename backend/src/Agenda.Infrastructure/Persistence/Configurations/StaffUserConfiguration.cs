using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class StaffUserConfiguration : IEntityTypeConfiguration<StaffUser>
{
    public void Configure(EntityTypeBuilder<StaffUser> builder)
    {
        builder.ToTable("StaffUsers");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();
        builder.Property(u => u.Email).HasMaxLength(254).IsRequired();
        builder.Property(u => u.Name).HasMaxLength(100).IsRequired();
        builder.Property(u => u.PasswordHash).HasMaxLength(200).IsRequired();
        builder.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);

        // D-27: concurrencia optimista. El panel manda la versión que leyó al editar; si alguien guardó en el medio, la
        // fila ya tiene otra y el UPDATE no actualiza nada.
        builder.Property<byte[]>(EntityVersions.Property).IsRowVersion();

        // Dos usuarios no pueden tener el mismo correo; también es el índice que usa el login para buscar.
        builder.HasIndex(u => u.Email).IsUnique();
    }
}
