using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class PasswordResetConfiguration : IEntityTypeConfiguration<PasswordReset>
{
    public void Configure(EntityTypeBuilder<PasswordReset> builder)
    {
        builder.ToTable("PasswordResets");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.CodeHash).HasMaxLength(64).IsRequired();
        builder.HasOne<StaffUser>().WithMany().HasForeignKey(r => r.StaffUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.CodeHash).IsUnique(); // El link se busca por su hash.
        builder.HasIndex(r => new { r.StaffUserId, r.RequestedUtc }); // ¿Pidió otro hace poco?
    }
}
