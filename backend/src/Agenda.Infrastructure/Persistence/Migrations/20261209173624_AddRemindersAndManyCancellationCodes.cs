using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agenda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRemindersAndManyCancellationCodes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderDueUtc",
                table: "Appointments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReminderQueuedUtc",
                table: "Appointments",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppointmentCancellationCodes",
                columns: table => new
                {
                    Hash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IssuedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppointmentCancellationCodes", x => new { x.AppointmentId, x.Hash });
                    table.ForeignKey(
                        name: "FK_AppointmentCancellationCodes_Appointments_AppointmentId",
                        column: x => x.AppointmentId,
                        principalTable: "Appointments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // Editado a mano: el hash que ya tenía cada cita pasa a la tabla nueva antes de borrar la columna, para que
            // los links de los correos ya enviados sigan funcionando. No se sabe cuándo se emitió: se usa la hora actual.
            migrationBuilder.Sql("""
                INSERT INTO AppointmentCancellationCodes (AppointmentId, Hash, IssuedUtc)
                SELECT Id, CancellationCodeHash, SYSUTCDATETIME()
                FROM Appointments
                WHERE CancellationCodeHash IS NOT NULL;
                """);

            // Las citas confirmadas que empiezan en más de 24 horas también reciben su recordatorio. Si faltan más de
            // 24 horas, se reservaron con más de 24 horas de anticipación, igual que exige Appointment.Book.
            migrationBuilder.Sql("""
                UPDATE Appointments
                SET ReminderDueUtc = DATEADD(HOUR, -24, StartUtc)
                WHERE Status = 'Confirmed' AND DATEADD(HOUR, -24, StartUtc) > SYSUTCDATETIME();
                """);

            migrationBuilder.DropColumn(
                name: "CancellationCodeHash",
                table: "Appointments");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_ReminderDueUtc",
                table: "Appointments",
                column: "ReminderDueUtc",
                filter: "[ReminderQueuedUtc] IS NULL AND [ReminderDueUtc] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CancellationCodeHash",
                table: "Appointments",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            // Editado a mano: al volver a una sola columna, se conserva el primer código de cada cita (el de la confirmación).
            migrationBuilder.Sql("""
                UPDATE a
                SET CancellationCodeHash = c.Hash
                FROM Appointments a
                CROSS APPLY (SELECT TOP 1 Hash FROM AppointmentCancellationCodes
                             WHERE AppointmentId = a.Id ORDER BY IssuedUtc) c;
                """);

            migrationBuilder.DropTable(
                name: "AppointmentCancellationCodes");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_ReminderDueUtc",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "ReminderDueUtc",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "ReminderQueuedUtc",
                table: "Appointments");
        }
    }
}
