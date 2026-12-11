using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint3_ObiectivRegiuni : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // obiectivul anual de kg al regiunii, pentru butoiul de pe hartă (raport, Figura 4b)
            migrationBuilder.AddColumn<int>(
                name: "obiectiv_kg_anual",
                table: "regiune",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_regiune_obiectiv",
                table: "regiune",
                sql: "obiectiv_kg_anual IS NULL OR obiectiv_kg_anual > 0");

            // v_clasament_regiuni primește și datele butoiului:
            // kg validate în ultimele 12 luni / obiectivul anual, cel mult 100%
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_clasament_regiuni;");
            migrationBuilder.Sql("""
                CREATE VIEW v_clasament_regiuni AS
                SELECT r.id AS regiune_id,
                       r.nume,
                       r.populatie,
                       r.obiectiv_kg_anual,
                       CAST(COALESCE(x.xp, 0) AS SIGNED) AS xp_30_zile,
                       CAST(COALESCE(x.voluntari, 0) AS SIGNED) AS voluntari_30_zile,
                       CAST(CASE WHEN r.populatie > 0 THEN COALESCE(x.xp, 0) / r.populatie * 100000 END AS DECIMAL(12,2)) AS scor,
                       CAST(COALESCE(k.kg, 0) AS DECIMAL(12,2)) AS kg_12_luni,
                       CAST(COALESCE(k.actiuni, 0) AS SIGNED) AS actiuni_12_luni,
                       CAST(COALESCE(v.voluntari, 0) AS SIGNED) AS voluntari_12_luni,
                       CAST(CASE WHEN r.obiectiv_kg_anual > 0 THEN LEAST(COALESCE(k.kg, 0) / r.obiectiv_kg_anual * 100, 100) END AS DECIMAL(5,1)) AS procent
                FROM regiune r
                LEFT JOIN (
                    SELECT o.regiune_id, SUM(t.valoare) AS xp, COUNT(DISTINCT t.utilizator_id) AS voluntari
                    FROM tranzactie_puncte t
                    JOIN inscriere i ON i.id = t.inscriere_id
                    JOIN actiune a ON a.id = i.actiune_id
                    JOIN oras o ON o.id = a.oras_id
                    WHERE t.moneda = 'XP' AND t.creata_la >= UTC_TIMESTAMP(6) - INTERVAL 30 DAY
                    GROUP BY o.regiune_id
                ) x ON x.regiune_id = r.id
                LEFT JOIN (
                    SELECT o.regiune_id, COUNT(DISTINCT a.id) AS actiuni, SUM(c.kg) AS kg
                    FROM actiune a
                    JOIN oras o ON o.id = a.oras_id
                    LEFT JOIN cantitate c ON c.actiune_id = a.id
                    WHERE a.status = 'VALIDATA' AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 12 MONTH
                    GROUP BY o.regiune_id
                ) k ON k.regiune_id = r.id
                LEFT JOIN (
                    SELECT o.regiune_id, COUNT(DISTINCT i.voluntar_id) AS voluntari
                    FROM actiune a
                    JOIN oras o ON o.id = a.oras_id
                    JOIN inscriere i ON i.actiune_id = a.id AND i.status = 'VALIDAT'
                    WHERE a.status = 'VALIDATA' AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 12 MONTH
                    GROUP BY o.regiune_id
                ) v ON v.regiune_id = r.id
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // view-ul înapoi la forma din Sprint3_Gamificare, înainte de a scoate coloana
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_clasament_regiuni;");
            migrationBuilder.Sql("""
                CREATE VIEW v_clasament_regiuni AS
                SELECT r.id AS regiune_id,
                       r.nume,
                       r.populatie,
                       CAST(COALESCE(x.xp, 0) AS SIGNED) AS xp_30_zile,
                       CAST(COALESCE(x.voluntari, 0) AS SIGNED) AS voluntari_30_zile,
                       CAST(CASE WHEN r.populatie > 0 THEN COALESCE(x.xp, 0) / r.populatie * 100000 END AS DECIMAL(12,2)) AS scor,
                       CAST(COALESCE(k.kg, 0) AS DECIMAL(12,2)) AS kg_total
                FROM regiune r
                LEFT JOIN (
                    SELECT o.regiune_id, SUM(t.valoare) AS xp, COUNT(DISTINCT t.utilizator_id) AS voluntari
                    FROM tranzactie_puncte t
                    JOIN inscriere i ON i.id = t.inscriere_id
                    JOIN actiune a ON a.id = i.actiune_id
                    JOIN oras o ON o.id = a.oras_id
                    WHERE t.moneda = 'XP' AND t.creata_la >= UTC_TIMESTAMP(6) - INTERVAL 30 DAY
                    GROUP BY o.regiune_id
                ) x ON x.regiune_id = r.id
                LEFT JOIN (
                    SELECT o.regiune_id, SUM(c.kg) AS kg
                    FROM cantitate c
                    JOIN actiune a ON a.id = c.actiune_id
                    JOIN oras o ON o.id = a.oras_id
                    WHERE a.status = 'VALIDATA'
                    GROUP BY o.regiune_id
                ) k ON k.regiune_id = r.id
                """);

            migrationBuilder.DropCheckConstraint(
                name: "ck_regiune_obiectiv",
                table: "regiune");

            migrationBuilder.DropColumn(
                name: "obiectiv_kg_anual",
                table: "regiune");
        }
    }
}
