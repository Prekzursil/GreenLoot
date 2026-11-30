using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint2_Moderare_Anulare_Validare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "anulata_la",
                table: "actiune",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motiv_anulare",
                table: "actiune",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "cantitate",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    actiune_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    material_id = table.Column<int>(type: "int", nullable: false),
                    kg = table.Column<decimal>(type: "decimal(7,2)", precision: 7, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cantitate", x => x.id);
                    table.CheckConstraint("ck_cantitate_kg", "kg >= 0");
                    table.ForeignKey(
                        name: "fk_cantitate_actiune_actiune_id",
                        column: x => x.actiune_id,
                        principalTable: "actiune",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_cantitate_material_material_id",
                        column: x => x.material_id,
                        principalTable: "material",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "jurnal_audit",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    actor_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    operatie = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    entitate = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    entitate_id = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    detalii = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    la = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_jurnal_audit", x => x.id);
                    table.ForeignKey(
                        name: "fk_jurnal_audit_utilizator_actor_id",
                        column: x => x.actor_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddCheckConstraint(
                name: "ck_actiune_anulata",
                table: "actiune",
                sql: "(status = 'ANULATA') = (anulata_la IS NOT NULL) AND (status = 'ANULATA') = (motiv_anulare IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_actiune_motiv_anulare",
                table: "actiune",
                sql: "motiv_anulare IN ('METEO','FORTA_MAJORA','ALTUL')");

            migrationBuilder.CreateIndex(
                name: "ix_cantitate_actiune_id_material_id",
                table: "cantitate",
                columns: new[] { "actiune_id", "material_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cantitate_material_id",
                table: "cantitate",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "ix_jurnal_audit_actor_id",
                table: "jurnal_audit",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "ix_jurnal_audit_entitate_entitate_id",
                table: "jurnal_audit",
                columns: new[] { "entitate", "entitate_id" });

            // 8.5 jurnalul de audit e doar de adăugare
            migrationBuilder.Sql("""
                CREATE TRIGGER t_jurnal_bu BEFORE UPDATE ON jurnal_audit FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Jurnalul de audit nu poate fi modificat';
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER t_jurnal_bd BEFORE DELETE ON jurnal_audit FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Jurnalul de audit nu poate fi modificat';
                """);

            // o acțiune nu trece în VALIDATA cât timp are înscrieri nedecise
            migrationBuilder.Sql("""
                CREATE TRIGGER t_actiune_validare_bu BEFORE UPDATE ON actiune FOR EACH ROW
                BEGIN
                    IF NEW.status = 'VALIDATA' AND OLD.status <> 'VALIDATA' AND EXISTS (
                        SELECT 1 FROM inscriere
                        WHERE actiune_id = NEW.id AND status IN ('INSCRIS', 'PREZENT_NEVALIDAT')) THEN
                        SIGNAL SQLSTATE '45000'
                            SET MESSAGE_TEXT = 'Acțiunea nu poate fi validată: există înscrieri nedecise (prezent / absent)';
                    END IF;
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_actiune_validare_bu;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_jurnal_bd;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_jurnal_bu;");

            migrationBuilder.DropTable(
                name: "cantitate");

            migrationBuilder.DropTable(
                name: "jurnal_audit");

            migrationBuilder.DropCheckConstraint(
                name: "ck_actiune_anulata",
                table: "actiune");

            migrationBuilder.DropCheckConstraint(
                name: "ck_actiune_motiv_anulare",
                table: "actiune");

            migrationBuilder.DropColumn(
                name: "anulata_la",
                table: "actiune");

            migrationBuilder.DropColumn(
                name: "motiv_anulare",
                table: "actiune");
        }
    }
}