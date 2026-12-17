using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Admin_RetrageriSiPublicareDirecta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // permisiunea explicită a administratorului de a publica acțiuni fără moderare; lipsește până când i-o dă (implicit false)
            migrationBuilder.AddColumn<bool>(
                name: "poate_publica_direct",
                table: "profil_coordonator",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "poate_publica_direct",
                table: "profil_coordonator");
        }
    }
}
