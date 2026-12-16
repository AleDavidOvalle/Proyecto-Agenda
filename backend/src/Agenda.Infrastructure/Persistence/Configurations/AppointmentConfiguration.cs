using Agenda.Domain.Appointments;
using Agenda.Domain.Employees;
using Agenda.Domain.Services;
using Agenda.Domain.Staff;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Agenda.Infrastructure.Persistence.Configurations;

internal sealed class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);

        // D-23: concurrencia optimista. SQL Server cambia esta columna cada vez que se actualiza la fila, y EF la agrega
        // al WHERE de cada UPDATE: si otro cambio se guardó primero, no se actualiza nada y el segundo falla. Es una
        // propiedad oculta (shadow): el dominio no necesita saber que existe.
        builder.Property<byte[]>(EntityVersions.Property).IsRowVersion();

        // La consulta del recordatorio: solo las citas a las que todavía les falta.
        builder.HasIndex(a => a.ReminderDueUtc).HasFilter("[ReminderQueuedUtc] IS NULL AND [ReminderDueUtc] IS NOT NULL");

        // D-15 y D-16: un código por correo, en su propia tabla; solo se guarda el hash.
        builder.OwnsMany(a => a.CancellationCodes, codes =>
        {
            codes.ToTable("AppointmentCancellationCodes");
            codes.WithOwner().HasForeignKey("AppointmentId");
            codes.HasKey("AppointmentId", nameof(IssuedCancellationCode.Hash));
            codes.Property(c => c.Hash).HasMaxLength(64);
        });

        // D-24: el historial de estados, en su propia tabla. Una fila por cambio; nunca se actualiza ni se borra.
        builder.OwnsMany(a => a.History, history =>
        {
            history.ToTable("AppointmentStatusChanges");
            history.WithOwner().HasForeignKey("AppointmentId");
            history.Property<int>("Id").ValueGeneratedOnAdd();
            history.HasKey("Id");
            history.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
            history.HasOne<StaffUser>().WithMany().HasForeignKey(c => c.StaffUserId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.HasOne<Employee>().WithMany().HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Service>().WithMany().HasForeignKey(a => a.ServiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.EmployeeId, a.StartUtc });

        builder.OwnsOne(a => a.Customer, customer =>
        {
            // Customer también es inmutable; Property() con el nombre de la columna basta para mapearlo.
            customer.Property(c => c.Name).HasColumnName("CustomerName").HasMaxLength(100);
            customer.Property(c => c.Email).HasColumnName("CustomerEmail").HasMaxLength(254);
            customer.Property(c => c.Phone).HasColumnName("CustomerPhone").HasMaxLength(30);
        });

        // D-03 y D-07: una fila por bloque de 15 minutos. El índice único filtrado es lo que impide la doble
        // reserva: dos bloques no liberados del mismo empleado no pueden empezar a la misma hora.
        builder.OwnsMany(a => a.Slots, slots =>
        {
            slots.ToTable("AppointmentSlots");
            slots.WithOwner().HasForeignKey("AppointmentId");
            slots.HasKey("AppointmentId", nameof(AppointmentSlot.StartUtc));
            slots.HasIndex(s => new { s.EmployeeId, s.StartUtc })
                .IsUnique()
                .HasFilter("[IsReleased] = 0")
                .HasDatabaseName("UX_AppointmentSlots_EmployeeId_StartUtc_Active");
        });
    }
}
