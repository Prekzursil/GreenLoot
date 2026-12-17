using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Audit_LimiteSiReguli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // coloanele care se scurtează (SEC-05): textele mai lungi decât noua limită se taie la limită,
            // ca migrarea să treacă și pe o bază de date cu texte lungi dinainte de limite
            migrationBuilder.Sql(
                "UPDATE actiune SET descriere = LEFT(descriere, 2000) WHERE CHAR_LENGTH(descriere) > 2000");
            migrationBuilder.Sql(
                "UPDATE actiune SET instructiuni = LEFT(instructiuni, 2000) WHERE CHAR_LENGTH(instructiuni) > 2000");
            migrationBuilder.Sql(
                "UPDATE actiune SET echipament = LEFT(echipament, 2000) WHERE CHAR_LENGTH(echipament) > 2000");
            migrationBuilder.Sql(
                "UPDATE actiune SET tinuta = LEFT(tinuta, 2000) WHERE CHAR_LENGTH(tinuta) > 2000");
            migrationBuilder.Sql(
                "UPDATE notificare SET mesaj = LEFT(mesaj, 1000) WHERE CHAR_LENGTH(mesaj) > 1000");

            migrationBuilder.AlterColumn<string>(
                name: "mesaj",
                table: "notificare",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "denumire",
                table: "material",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(40)",
                oldMaxLength: 40)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "denumire",
                table: "institutie",
                type: "varchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(150)",
                oldMaxLength: 150)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "comentariu",
                table: "feedback",
                type: "varchar(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(500)",
                oldMaxLength: 500,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "titlu",
                table: "actiune",
                type: "varchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(120)",
                oldMaxLength: 120)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "tinuta",
                table: "actiune",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "slug",
                table: "actiune",
                type: "varchar(220)",
                maxLength: 220,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(80)",
                oldMaxLength: 80)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "instructiuni",
                table: "actiune",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "echipament",
                table: "actiune",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "descriere",
                table: "actiune",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "ix_tranzactie_puncte_inscriere_id_moneda_motiv",
                table: "tranzactie_puncte",
                columns: new[] { "inscriere_id", "moneda", "motiv" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_jurnal_audit_operatie_entitate_id",
                table: "jurnal_audit",
                columns: new[] { "operatie", "entitate_id" });

            migrationBuilder.CreateIndex(
                name: "ix_actiune_status_inceput",
                table: "actiune",
                columns: new[] { "status", "inceput" });

            migrationBuilder.CreateIndex(
                name: "ix_actiune_status_sfarsit",
                table: "actiune",
                columns: new[] { "status", "sfarsit" });

            // ---------- limitele care aveau valoare fixă în cod trec în parametru_gamificare (CR-2.2) ----------
            // Rândurile se inserează prin SQL, nu prin HasData: seed-ul modelului rămâne tabelul 3.5.4 din raport,
            // iar condiția WHERE NOT EXISTS face pasul repetabil.
            migrationBuilder.Sql("""
                INSERT INTO parametru_gamificare (cheie, valoare, descriere)
                SELECT 'MAX_RECUNOASTERI_ACTIUNE', 3, 'recunoașteri cel mult pe acțiune (raport, 6.4)'
                FROM DUAL
                WHERE NOT EXISTS (SELECT 1 FROM parametru_gamificare WHERE cheie = 'MAX_RECUNOASTERI_ACTIUNE')
                """);

            migrationBuilder.Sql("""
                INSERT INTO parametru_gamificare (cheie, valoare, descriere)
                SELECT 'ACTIUNI_MINIME_SCOR', 2, 'sub atâtea acțiuni validate în ultimele 90 de zile coordonatorul are rangul Nou și scorul neutru (raport, 3.5.9)'
                FROM DUAL
                WHERE NOT EXISTS (SELECT 1 FROM parametru_gamificare WHERE cheie = 'ACTIUNI_MINIME_SCOR')
                """);

            migrationBuilder.Sql("""
                INSERT INTO parametru_gamificare (cheie, valoare, descriere)
                SELECT 'PRAG_SILVICULTOR', 60, 'scorul minim pentru rangul Silvicultor (raport, 3.5.9)'
                FROM DUAL
                WHERE NOT EXISTS (SELECT 1 FROM parametru_gamificare WHERE cheie = 'PRAG_SILVICULTOR')
                """);

            migrationBuilder.Sql("""
                INSERT INTO parametru_gamificare (cheie, valoare, descriere)
                SELECT 'PRAG_PAZITOR', 80, 'scorul minim pentru rangul Păzitor al pădurii (raport, 3.5.9)'
                FROM DUAL
                WHERE NOT EXISTS (SELECT 1 FROM parametru_gamificare WHERE cheie = 'PRAG_PAZITOR')
                """);

            // triggerul de recunoaștere citește limita din parametru_gamificare, aceeași pe care o citește
            // ValidareService (CR-2.2). MySQL nu are CREATE TRIGGER IF NOT EXISTS, deci triggerul se înlocuiește.
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_recunoastere_bi;");

            migrationBuilder.Sql("""
                CREATE TRIGGER t_recunoastere_bi BEFORE INSERT ON recunoastere FOR EACH ROW
                BEGIN
                    DECLARE v_status VARCHAR(20);
                    DECLARE v_actiune CHAR(36);
                    DECLARE v_blocat CHAR(36);
                    DECLARE v_nr INT;
                    DECLARE v_max INT;

                    SELECT status, actiune_id INTO v_status, v_actiune
                    FROM inscriere WHERE id = NEW.inscriere_id;

                    IF v_status IS NULL OR v_status <> 'VALIDAT' THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Recunoașterea se acordă doar pentru o participare validată';
                    END IF;

                    -- blochează acțiunea: două recunoașteri simultane nu pot depăși împreună limita
                    SELECT id INTO v_blocat FROM actiune WHERE id = v_actiune FOR UPDATE;

                    -- limita din parametru_gamificare (MAX_RECUNOASTERI_ACTIUNE); fără rând, valoarea din raport
                    SELECT COALESCE(MAX(valoare), 3) INTO v_max
                    FROM parametru_gamificare WHERE cheie = 'MAX_RECUNOASTERI_ACTIUNE';

                    SELECT COUNT(*) INTO v_nr
                    FROM recunoastere r JOIN inscriere i ON i.id = r.inscriere_id
                    WHERE i.actiune_id = v_actiune;

                    IF v_nr >= v_max THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'O acțiune poate avea un număr limitat de recunoașteri (MAX_RECUNOASTERI_ACTIUNE)';
                    END IF;
                END
                """);

            // scorul și rangul coordonatorului (3.5.9), pe ultimele 90 de zile. Pragurile și numărul minim
            // de acțiuni vin din parametru_gamificare, ca în PanouCoordonatorService (CR-2.2).
            migrationBuilder.Sql("""
                CREATE OR REPLACE VIEW v_scor_coordonator AS
                WITH
                a90 AS (
                    -- A: acțiunile desfășurate în fereastră, plus anulările tardive nejustificate (E13)
                    SELECT a.id, a.coordonator_id, a.status, a.sfarsit, a.validata_la
                    FROM actiune a
                    WHERE (a.status IN ('DESFASURATA', 'VALIDATA', 'NEVALIDATA') AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 90 DAY)
                       OR (a.status = 'ANULATA' AND a.motiv_anulare = 'ALTUL'
                           AND a.anulata_la > a.inceput - INTERVAL 24 HOUR
                           AND a.anulata_la >= UTC_TIMESTAMP(6) - INTERVAL 90 DAY)
                ),
                actiuni AS (
                    SELECT coordonator_id,
                           COUNT(*) AS nr_a,
                           SUM(status = 'VALIDATA') AS nr_av,
                           SUM(status = 'VALIDATA'
                               AND validata_la <= sfarsit + INTERVAL 7 DAY
                               AND EXISTS (SELECT 1 FROM cantitate c WHERE c.actiune_id = a90.id)) AS nr_prompte
                    FROM a90
                    GROUP BY coordonator_id
                ),
                prezenta AS (
                    -- P: voluntari validați / înscriși la începutul acțiunii (fără cei retrași înainte de început)
                    SELECT a.coordonator_id,
                           SUM(i.status = 'VALIDAT') AS validati,
                           SUM(i.status <> 'RETRAS' OR i.retras_la >= a2.inceput) AS la_inceput
                    FROM a90 a
                    JOIN actiune a2 ON a2.id = a.id
                    JOIN inscriere i ON i.actiune_id = a.id
                    WHERE a.status = 'VALIDATA'
                    GROUP BY a.coordonator_id
                ),
                note AS (
                    -- F: notele din participările validate (un comentariu ascuns își păstrează nota)
                    SELECT a.coordonator_id, COUNT(*) AS n, SUM(f.nota) AS suma
                    FROM a90 a
                    JOIN inscriere i ON i.actiune_id = a.id AND i.status = 'VALIDAT'
                    JOIN feedback f ON f.inscriere_id = i.id
                    WHERE a.status = 'VALIDATA'
                    GROUP BY a.coordonator_id
                ),
                revenire AS (
                    -- Rv: pe 365 de zile, voluntari cu cel puțin 2 participări validate / voluntari distincți validați
                    SELECT x.coordonator_id, COUNT(*) AS distincti, SUM(x.n >= 2) AS fideli
                    FROM (
                        SELECT a.coordonator_id, i.voluntar_id, COUNT(*) AS n
                        FROM actiune a
                        JOIN inscriere i ON i.actiune_id = a.id
                        WHERE a.status = 'VALIDATA' AND i.status = 'VALIDAT'
                          AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 365 DAY
                        GROUP BY a.coordonator_id, i.voluntar_id
                    ) x
                    GROUP BY x.coordonator_id
                ),
                parametri AS (
                    -- pragurile rangurilor și numărul minim de acțiuni (3.5.9), din parametru_gamificare;
                    -- fără rândurile respective se folosesc valorile din raport
                    SELECT COALESCE(MAX(CASE WHEN cheie = 'ACTIUNI_MINIME_SCOR' THEN valoare END), 2) AS actiuni_minime,
                           COALESCE(MAX(CASE WHEN cheie = 'PRAG_SILVICULTOR' THEN valoare END), 60) AS prag_silvicultor,
                           COALESCE(MAX(CASE WHEN cheie = 'PRAG_PAZITOR' THEN valoare END), 80) AS prag_pazitor
                    FROM parametru_gamificare
                    WHERE cheie IN ('ACTIUNI_MINIME_SCOR', 'PRAG_SILVICULTOR', 'PRAG_PAZITOR')
                ),
                componente AS (
                    SELECT pc.utilizator_id AS coordonator_id,
                           COALESCE(ac.nr_av, 0) AS nr_av,
                           COALESCE(n.n, 0) AS nr_note,
                           n.suma / NULLIF(n.n, 0) AS nota_medie,
                           ((5 * 4.0 + COALESCE(n.suma, 0)) / (5 + COALESCE(n.n, 0)) - 1) / 4 AS fn,
                           COALESCE(p.validati / NULLIF(p.la_inceput, 0), 0) AS p,
                           COALESCE(ac.nr_prompte / NULLIF(ac.nr_a, 0), 0) AS t,
                           COALESCE(rv.fideli / NULLIF(rv.distincti, 0), 0) AS rv,
                           LEAST(COALESCE(ac.nr_av, 0) / 6, 1) AS an
                    FROM profil_coordonator pc
                    LEFT JOIN actiuni ac ON ac.coordonator_id = pc.utilizator_id
                    LEFT JOIN prezenta p ON p.coordonator_id = pc.utilizator_id
                    LEFT JOIN note n ON n.coordonator_id = pc.utilizator_id
                    LEFT JOIN revenire rv ON rv.coordonator_id = pc.utilizator_id
                    WHERE pc.status_cerere = 'APROBAT'
                ),
                scor AS (
                    SELECT c.*, ROUND(100 * (0.30 * fn + 0.20 * p + 0.20 * t + 0.15 * rv + 0.15 * an)) AS sc
                    FROM componente c
                )
                SELECT s.coordonator_id,
                       CAST(s.nr_av AS SIGNED) AS nr_actiuni_validate,
                       CAST(s.nr_note AS SIGNED) AS nr_note,
                       CAST(s.nota_medie AS DECIMAL(4,2)) AS nota_medie,
                       CAST(s.fn AS DECIMAL(6,4)) AS feedback,
                       CAST(s.p AS DECIMAL(6,4)) AS prezenta,
                       CAST(s.t AS DECIMAL(6,4)) AS promptitudine,
                       CAST(s.rv AS DECIMAL(6,4)) AS revenire,
                       CAST(s.an AS DECIMAL(6,4)) AS volum,
                       CAST(CASE WHEN s.nr_av < pm.actiuni_minime THEN 50 ELSE s.sc END AS SIGNED) AS scor,
                       CASE WHEN s.nr_av < pm.actiuni_minime THEN 'NOU'
                            WHEN s.sc >= pm.prag_pazitor THEN 'PAZITOR'
                            WHEN s.sc >= pm.prag_silvicultor THEN 'SILVICULTOR'
                            ELSE 'GRADINAR' END AS rang
                FROM scor s
                CROSS JOIN parametri pm
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // triggerul și view-ul revin la constantele din Sprint3_Gamificare, iar parametrii noi se șterg
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_recunoastere_bi;");

            migrationBuilder.Sql("""
                CREATE TRIGGER t_recunoastere_bi BEFORE INSERT ON recunoastere FOR EACH ROW
                BEGIN
                    DECLARE v_status VARCHAR(20);
                    DECLARE v_actiune CHAR(36);
                    DECLARE v_blocat CHAR(36);
                    DECLARE v_nr INT;

                    SELECT status, actiune_id INTO v_status, v_actiune
                    FROM inscriere WHERE id = NEW.inscriere_id;

                    IF v_status IS NULL OR v_status <> 'VALIDAT' THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Recunoașterea se acordă doar pentru o participare validată';
                    END IF;

                    -- blochează acțiunea: două recunoașteri simultane nu pot depăși împreună limita
                    SELECT id INTO v_blocat FROM actiune WHERE id = v_actiune FOR UPDATE;

                    SELECT COUNT(*) INTO v_nr
                    FROM recunoastere r JOIN inscriere i ON i.id = r.inscriere_id
                    WHERE i.actiune_id = v_actiune;

                    IF v_nr >= 3 THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'O acțiune poate avea cel mult 3 recunoașteri';
                    END IF;
                END
                """);

            migrationBuilder.Sql("""
                CREATE OR REPLACE VIEW v_scor_coordonator AS
                WITH
                a90 AS (
                    -- A: acțiunile desfășurate în fereastră, plus anulările tardive nejustificate (E13)
                    SELECT a.id, a.coordonator_id, a.status, a.sfarsit, a.validata_la
                    FROM actiune a
                    WHERE (a.status IN ('DESFASURATA', 'VALIDATA', 'NEVALIDATA') AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 90 DAY)
                       OR (a.status = 'ANULATA' AND a.motiv_anulare = 'ALTUL'
                           AND a.anulata_la > a.inceput - INTERVAL 24 HOUR
                           AND a.anulata_la >= UTC_TIMESTAMP(6) - INTERVAL 90 DAY)
                ),
                actiuni AS (
                    SELECT coordonator_id,
                           COUNT(*) AS nr_a,
                           SUM(status = 'VALIDATA') AS nr_av,
                           SUM(status = 'VALIDATA'
                               AND validata_la <= sfarsit + INTERVAL 7 DAY
                               AND EXISTS (SELECT 1 FROM cantitate c WHERE c.actiune_id = a90.id)) AS nr_prompte
                    FROM a90
                    GROUP BY coordonator_id
                ),
                prezenta AS (
                    -- P: voluntari validați / înscriși la începutul acțiunii (fără cei retrași înainte de început)
                    SELECT a.coordonator_id,
                           SUM(i.status = 'VALIDAT') AS validati,
                           SUM(i.status <> 'RETRAS' OR i.retras_la >= a2.inceput) AS la_inceput
                    FROM a90 a
                    JOIN actiune a2 ON a2.id = a.id
                    JOIN inscriere i ON i.actiune_id = a.id
                    WHERE a.status = 'VALIDATA'
                    GROUP BY a.coordonator_id
                ),
                note AS (
                    -- F: notele din participările validate (un comentariu ascuns își păstrează nota)
                    SELECT a.coordonator_id, COUNT(*) AS n, SUM(f.nota) AS suma
                    FROM a90 a
                    JOIN inscriere i ON i.actiune_id = a.id AND i.status = 'VALIDAT'
                    JOIN feedback f ON f.inscriere_id = i.id
                    WHERE a.status = 'VALIDATA'
                    GROUP BY a.coordonator_id
                ),
                revenire AS (
                    -- Rv: pe 365 de zile, voluntari cu cel puțin 2 participări validate / voluntari distincți validați
                    SELECT x.coordonator_id, COUNT(*) AS distincti, SUM(x.n >= 2) AS fideli
                    FROM (
                        SELECT a.coordonator_id, i.voluntar_id, COUNT(*) AS n
                        FROM actiune a
                        JOIN inscriere i ON i.actiune_id = a.id
                        WHERE a.status = 'VALIDATA' AND i.status = 'VALIDAT'
                          AND a.inceput >= UTC_TIMESTAMP(6) - INTERVAL 365 DAY
                        GROUP BY a.coordonator_id, i.voluntar_id
                    ) x
                    GROUP BY x.coordonator_id
                ),
                componente AS (
                    SELECT pc.utilizator_id AS coordonator_id,
                           COALESCE(ac.nr_av, 0) AS nr_av,
                           COALESCE(n.n, 0) AS nr_note,
                           n.suma / NULLIF(n.n, 0) AS nota_medie,
                           ((5 * 4.0 + COALESCE(n.suma, 0)) / (5 + COALESCE(n.n, 0)) - 1) / 4 AS fn,
                           COALESCE(p.validati / NULLIF(p.la_inceput, 0), 0) AS p,
                           COALESCE(ac.nr_prompte / NULLIF(ac.nr_a, 0), 0) AS t,
                           COALESCE(rv.fideli / NULLIF(rv.distincti, 0), 0) AS rv,
                           LEAST(COALESCE(ac.nr_av, 0) / 6, 1) AS an
                    FROM profil_coordonator pc
                    LEFT JOIN actiuni ac ON ac.coordonator_id = pc.utilizator_id
                    LEFT JOIN prezenta p ON p.coordonator_id = pc.utilizator_id
                    LEFT JOIN note n ON n.coordonator_id = pc.utilizator_id
                    LEFT JOIN revenire rv ON rv.coordonator_id = pc.utilizator_id
                    WHERE pc.status_cerere = 'APROBAT'
                ),
                scor AS (
                    SELECT c.*, ROUND(100 * (0.30 * fn + 0.20 * p + 0.20 * t + 0.15 * rv + 0.15 * an)) AS sc
                    FROM componente c
                )
                SELECT coordonator_id,
                       CAST(nr_av AS SIGNED) AS nr_actiuni_validate,
                       CAST(nr_note AS SIGNED) AS nr_note,
                       CAST(nota_medie AS DECIMAL(4,2)) AS nota_medie,
                       CAST(fn AS DECIMAL(6,4)) AS feedback,
                       CAST(p AS DECIMAL(6,4)) AS prezenta,
                       CAST(t AS DECIMAL(6,4)) AS promptitudine,
                       CAST(rv AS DECIMAL(6,4)) AS revenire,
                       CAST(an AS DECIMAL(6,4)) AS volum,
                       CAST(CASE WHEN nr_av < 2 THEN 50 ELSE sc END AS SIGNED) AS scor,
                       CASE WHEN nr_av < 2 THEN 'NOU'
                            WHEN sc >= 80 THEN 'PAZITOR'
                            WHEN sc >= 60 THEN 'SILVICULTOR'
                            ELSE 'GRADINAR' END AS rang
                FROM scor
                """);

            migrationBuilder.Sql(
                "DELETE FROM parametru_gamificare WHERE cheie IN ('MAX_RECUNOASTERI_ACTIUNE', 'ACTIUNI_MINIME_SCOR', 'PRAG_SILVICULTOR', 'PRAG_PAZITOR')");

            // coloanele care se scurtesc la revenire: textele peste limita veche se taie la limită
            migrationBuilder.Sql(
                "UPDATE actiune SET titlu = LEFT(titlu, 120) WHERE CHAR_LENGTH(titlu) > 120");
            migrationBuilder.Sql(
                "UPDATE actiune SET slug = LEFT(slug, 80) WHERE CHAR_LENGTH(slug) > 80");
            migrationBuilder.Sql(
                "UPDATE material SET denumire = LEFT(denumire, 40) WHERE CHAR_LENGTH(denumire) > 40");
            migrationBuilder.Sql(
                "UPDATE institutie SET denumire = LEFT(denumire, 150) WHERE CHAR_LENGTH(denumire) > 150");
            migrationBuilder.Sql(
                "UPDATE feedback SET comentariu = LEFT(comentariu, 500) WHERE CHAR_LENGTH(comentariu) > 500");

            migrationBuilder.DropIndex(
                name: "ix_tranzactie_puncte_inscriere_id_moneda_motiv",
                table: "tranzactie_puncte");

            migrationBuilder.DropIndex(
                name: "ix_jurnal_audit_operatie_entitate_id",
                table: "jurnal_audit");

            migrationBuilder.DropIndex(
                name: "ix_actiune_status_inceput",
                table: "actiune");

            migrationBuilder.DropIndex(
                name: "ix_actiune_status_sfarsit",
                table: "actiune");

            migrationBuilder.AlterColumn<string>(
                name: "mesaj",
                table: "notificare",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(1000)",
                oldMaxLength: 1000)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "denumire",
                table: "material",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(100)",
                oldMaxLength: 100)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "denumire",
                table: "institutie",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(200)",
                oldMaxLength: 200)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "comentariu",
                table: "feedback",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(1000)",
                oldMaxLength: 1000,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "titlu",
                table: "actiune",
                type: "varchar(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(200)",
                oldMaxLength: 200)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "tinuta",
                table: "actiune",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "slug",
                table: "actiune",
                type: "varchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(220)",
                oldMaxLength: 220)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "instructiuni",
                table: "actiune",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "echipament",
                table: "actiune",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(2000)",
                oldMaxLength: 2000,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "descriere",
                table: "actiune",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(2000)",
                oldMaxLength: 2000)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
