using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint2_Gamificare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "ak_inscriere_id_voluntar_id",
                table: "inscriere",
                columns: new[] { "id", "voluntar_id" });

            migrationBuilder.CreateTable(
                name: "nivel",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    nume = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    xp_minim = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nivel", x => x.id);
                    table.CheckConstraint("ck_nivel_xp", "xp_minim >= 0");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "parametru_gamificare",
                columns: table => new
                {
                    cheie = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    valoare = table.Column<decimal>(type: "decimal(10,3)", precision: 10, scale: 3, nullable: false),
                    descriere = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_parametru_gamificare", x => x.cheie);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "tranzactie_puncte",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    utilizator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    inscriere_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    moneda = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    valoare = table.Column<int>(type: "int", nullable: false),
                    motiv = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    creata_la = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tranzactie_puncte", x => x.id);
                    table.CheckConstraint("ck_tranzactie_moneda", "moneda IN ('XP','FRUNZE')");
                    table.CheckConstraint("ck_tranzactie_motiv", "motiv IN ('PARTICIPARE','BONUS_PRIMA','BONUS_EXPLORATOR','BONUS_IMPACT','BONUS_RECUNOASTERE','BONUS_ECHIPA','BONUS_FOTO','FEEDBACK','ANULARE')");
                    table.CheckConstraint("ck_tranzactie_valoare", "valoare <> 0 AND (valoare > 0 OR motiv = 'ANULARE')");
                    table.ForeignKey(
                        name: "fk_tranzactie_puncte_inscriere_inscriere_id_utilizator_id",
                        columns: x => new { x.inscriere_id, x.utilizator_id },
                        principalTable: "inscriere",
                        principalColumns: new[] { "id", "voluntar_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_tranzactie_puncte_profil_voluntar_utilizator_id",
                        column: x => x.utilizator_id,
                        principalTable: "profil_voluntar",
                        principalColumn: "utilizator_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "nivel",
                columns: new[] { "id", "nume", "xp_minim" },
                values: new object[,]
                {
                    { (short)1, "Sămânță", 0 },
                    { (short)2, "Răsad", 150 },
                    { (short)3, "Puiet", 300 },
                    { (short)4, "Copac tânăr", 500 },
                    { (short)5, "Copac falnic", 1000 }
                });

            migrationBuilder.InsertData(
                table: "parametru_gamificare",
                columns: new[] { "cheie", "descriere", "valoare" },
                values: new object[,]
                {
                    { "BONUS_EXPLORATOR", "acțiune în alt oraș decât cel de reședință", 15m },
                    { "BONUS_FEEDBACK", "evaluarea acțiunii (Sprint 3)", 5m },
                    { "BONUS_IMPACT_MARE", "cantitate medie pe participant de cel puțin KG_IMPACT_MARE", 20m },
                    { "BONUS_IMPACT_MIC", "cantitate medie pe participant de cel puțin KG_IMPACT_MIC", 10m },
                    { "BONUS_PRIMA", "prima participare validată (Primul pas)", 30m },
                    { "BOOST_PROCENT", "boost-ul de recunoaștere, procent din XP-ul de bază (Sprint 3)", 10m },
                    { "BOOST_ZILE", "valabilitatea boost-ului, în zile (Sprint 3)", 30m },
                    { "CAPACITATE_CONTAINER", "câte sticle încap în containerul SGR până se golește", 100m },
                    { "KG_IMPACT_MARE", "kg pe participant pentru bonusul de impact mare", 15m },
                    { "KG_IMPACT_MIC", "kg pe participant pentru bonusul de impact mic", 8m },
                    { "KG_SUSPECT", "peste această cantitate pe participant nu se acordă bonus (R3)", 60m },
                    { "MULT_MAX", "multiplicatorul maxim al seriei", 1.5m },
                    { "ORE_MAX", "ore validate luate în calcul, cel mult, pe acțiune", 6m },
                    { "PAS_SERIE", "creșterea multiplicatorului pe lună de serie", 0.1m },
                    { "PLAFON_ZI", "XP maxim pentru acțiunile dintr-o zi", 150m },
                    { "RATA_FRUNZE", "Frunze = XP acordat / RATA_FRUNZE (rotunjit în jos)", 10m },
                    { "XP_BAZA", "XP pentru orice participare validată", 20m },
                    { "XP_ORA", "XP pentru fiecare oră validată", 10m }
                });

            migrationBuilder.CreateIndex(
                name: "ix_nivel_xp_minim",
                table: "nivel",
                column: "xp_minim",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tranzactie_puncte_inscriere_id_utilizator_id",
                table: "tranzactie_puncte",
                columns: new[] { "inscriere_id", "utilizator_id" });

            migrationBuilder.CreateIndex(
                name: "ix_tranzactie_puncte_utilizator_id_moneda",
                table: "tranzactie_puncte",
                columns: new[] { "utilizator_id", "moneda" });

            // registrul de puncte e doar de adăugare (raport, 6.4, CC-S2)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_tranzactie_bu BEFORE UPDATE ON tranzactie_puncte FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Registrul de puncte este doar de adăugare; folosiți o anulare';
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER t_tranzactie_bd BEFORE DELETE ON tranzactie_puncte FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Registrul de puncte este doar de adăugare; folosiți o anulare';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_tranzactie_bd;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_tranzactie_bu;");

            migrationBuilder.DropTable(
                name: "nivel");

            migrationBuilder.DropTable(
                name: "parametru_gamificare");

            migrationBuilder.DropTable(
                name: "tranzactie_puncte");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_inscriere_id_voluntar_id",
                table: "inscriere");
        }
    }
}
