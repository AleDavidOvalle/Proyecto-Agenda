using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Agenda.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStaffUserRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Editada a mano (D-25): EF ponía "" como valor para los usuarios que ya existen, y "" no es ningún rol.
            // Quedan como dueños: hasta ahora cualquier usuario configuraba el negocio, así que nadie pierde acceso.
            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "StaffUsers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Owner");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Role",
                table: "StaffUsers");
        }
    }
}
