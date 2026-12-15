using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint3_PopulatieSudulTransilvaniei : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Sudul Transilvaniei: Alba, Hunedoara, Sibiu, Brașov, Covasna, Harghita (recensământul 2021: 2.114.530)
            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 3,
                column: "populatie",
                value: 2110000);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 3,
                column: "populatie",
                value: 2270000);
        }
    }
}
