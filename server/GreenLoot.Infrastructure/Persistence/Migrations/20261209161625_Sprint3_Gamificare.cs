using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Sprint3_Gamificare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddUniqueConstraint(
                name: "ak_tranzactie_puncte_id_inscriere_id_utilizator_id",
                table: "tranzactie_puncte",
                columns: new[] { "id", "inscriere_id", "utilizator_id" });

            migrationBuilder.CreateTable(
                name: "feedback",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    inscriere_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    nota = table.Column<short>(type: "smallint", nullable: false),
                    comentariu = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ascuns = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    creat_la = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feedback", x => x.id);
                    table.CheckConstraint("ck_feedback_nota", "nota BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_feedback_inscriere_inscriere_id",
                        column: x => x.inscriere_id,
                        principalTable: "inscriere",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "insigna",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    cod = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    nume = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    descriere = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rol_tinta = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    element_copac = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    epic = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_insigna", x => x.id);
                    table.CheckConstraint("ck_insigna_epic", "epic IN (1, 2)");
                    table.CheckConstraint("ck_insigna_rol", "rol_tinta IN ('VOLUNTAR','COORDONATOR')");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "notificare",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    utilizator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    tip = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    mesaj = table.Column<string>(type: "text", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    link = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    citita = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    creata_la = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notificare", x => x.id);
                    table.ForeignKey(
                        name: "fk_notificare_utilizator_utilizator_id",
                        column: x => x.utilizator_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "recunoastere",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    inscriere_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    voluntar_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    mesaj = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    procent = table.Column<short>(type: "smallint", nullable: false),
                    acordata_la = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    expira_la = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    revocata = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recunoastere", x => x.id);
                    table.UniqueConstraint("ak_recunoastere_id_voluntar_id", x => new { x.id, x.voluntar_id });
                    table.CheckConstraint("ck_recunoastere_expira", "expira_la > acordata_la");
                    table.CheckConstraint("ck_recunoastere_procent", "procent BETWEEN 1 AND 100");
                    table.ForeignKey(
                        name: "fk_recunoastere_inscriere_inscriere_id_voluntar_id",
                        columns: x => new { x.inscriere_id, x.voluntar_id },
                        principalTable: "inscriere",
                        principalColumns: new[] { "id", "voluntar_id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "insigna_obtinuta",
                columns: table => new
                {
                    utilizator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    insigna_id = table.Column<int>(type: "int", nullable: false),
                    obtinuta_la = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    revocata = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_insigna_obtinuta", x => new { x.utilizator_id, x.insigna_id });
                    table.ForeignKey(
                        name: "fk_insigna_obtinuta_insigna_insigna_id",
                        column: x => x.insigna_id,
                        principalTable: "insigna",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_insigna_obtinuta_utilizator_utilizator_id",
                        column: x => x.utilizator_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "folosire_boost",
                columns: table => new
                {
                    recunoastere_id = table.Column<int>(type: "int", nullable: false),
                    voluntar_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    tranzactie_id = table.Column<long>(type: "bigint", nullable: false),
                    inscriere_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_folosire_boost", x => new { x.recunoastere_id, x.voluntar_id });
                    table.ForeignKey(
                        name: "fk_folosire_boost_recunoastere_recunoastere_id_voluntar_id",
                        columns: x => new { x.recunoastere_id, x.voluntar_id },
                        principalTable: "recunoastere",
                        principalColumns: new[] { "id", "voluntar_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_folosire_boost_tranzactie_puncte_tranzactie_id_inscriere_id_",
                        columns: x => new { x.tranzactie_id, x.inscriere_id, x.voluntar_id },
                        principalTable: "tranzactie_puncte",
                        principalColumns: new[] { "id", "inscriere_id", "utilizator_id" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "insigna",
                columns: new[] { "id", "cod", "descriere", "element_copac", "epic", "nume", "rol_tinta" },
                values: new object[,]
                {
                    { 1, "PRIMUL_PAS", "Prima participare validată.", "floare_alba", (short)1, "Primul pas", "VOLUNTAR" },
                    { 2, "EXPLORATOR", "Participări validate în 3 orașe diferite.", "fluture", (short)1, "Explorator", "VOLUNTAR" },
                    { 3, "FIDEL", "Seria lunară a ajuns la 3 luni.", "cuib", (short)1, "Fidel", "VOLUNTAR" },
                    { 4, "NEOBOSIT", "50 de ore validate.", "ramura_noua", (short)1, "Neobosit", "VOLUNTAR" },
                    { 5, "APRECIAT", "3 recunoașteri de la coordonatori.", "stea", (short)1, "Apreciat", "VOLUNTAR" },
                    { 6, "DE_INCREDERE", "Indicele de fiabilitate cel puțin 0,9 și cel puțin 5 participări validate.", "bufnita", (short)1, "De încredere", "VOLUNTAR" },
                    { 7, "ZIUA_CURATENIEI", "Participare validată în a treia sâmbătă din septembrie.", "ghinda_aurie", (short)1, "Ziua Curățeniei", "VOLUNTAR" },
                    { 8, "SPECIALIST_1", "5 participări validate cu plasticul ca material principal.", "frunza_mare_1", (short)1, "Specialist Plastic", "VOLUNTAR" },
                    { 9, "SPECIALIST_2", "5 participări validate cu hârtia și cartonul ca material principal.", "frunza_mare_2", (short)1, "Specialist Hârtie și carton", "VOLUNTAR" },
                    { 10, "SPECIALIST_3", "5 participări validate cu sticla ca material principal.", "frunza_mare_3", (short)1, "Specialist Sticlă", "VOLUNTAR" },
                    { 11, "SPECIALIST_4", "5 participări validate cu metalul ca material principal.", "frunza_mare_4", (short)1, "Specialist Metal", "VOLUNTAR" },
                    { 12, "SPECIALIST_5", "5 participări validate cu deșeurile mixte ca material principal.", "frunza_mare_5", (short)1, "Specialist Deșeuri mixte", "VOLUNTAR" },
                    { 13, "COECHIPIER", "3 participări validate împreună cu Echipa Verde.", "pereche_pasari", (short)2, "Coechipier", "VOLUNTAR" },
                    { 14, "OCHI_DE_FOTOGRAF", "Fotografii acceptate la 5 acțiuni.", "curcubeu", (short)2, "Ochi de fotograf", "VOLUNTAR" }
                });

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 1,
                column: "populatie",
                value: 5800000);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 2,
                column: "populatie",
                value: 1870000);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 3,
                column: "populatie",
                value: 2270000);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 4,
                column: "populatie",
                value: 850000);

            migrationBuilder.CreateIndex(
                name: "ix_tranzactie_puncte_utilizator_id_creata_la",
                table: "tranzactie_puncte",
                columns: new[] { "utilizator_id", "creata_la" });

            migrationBuilder.CreateIndex(
                name: "ix_feedback_inscriere_id",
                table: "feedback",
                column: "inscriere_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_folosire_boost_inscriere_id",
                table: "folosire_boost",
                column: "inscriere_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_folosire_boost_tranzactie_id",
                table: "folosire_boost",
                column: "tranzactie_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_folosire_boost_tranzactie_id_inscriere_id_voluntar_id",
                table: "folosire_boost",
                columns: new[] { "tranzactie_id", "inscriere_id", "voluntar_id" });

            migrationBuilder.CreateIndex(
                name: "ix_insigna_cod",
                table: "insigna",
                column: "cod",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_insigna_obtinuta_insigna_id",
                table: "insigna_obtinuta",
                column: "insigna_id");

            migrationBuilder.CreateIndex(
                name: "ix_notificare_utilizator_id_citita_creata_la",
                table: "notificare",
                columns: new[] { "utilizator_id", "citita", "creata_la" });

            migrationBuilder.CreateIndex(
                name: "ix_recunoastere_inscriere_id",
                table: "recunoastere",
                column: "inscriere_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_recunoastere_inscriere_id_voluntar_id",
                table: "recunoastere",
                columns: new[] { "inscriere_id", "voluntar_id" });

            migrationBuilder.CreateIndex(
                name: "ix_recunoastere_voluntar_id_expira_la",
                table: "recunoastere",
                columns: new[] { "voluntar_id", "expira_la" });

            // ---------- reguli între tabele și view-uri (raport, 6.4 și 6.6) ----------
            // recunoaștere doar pentru o participare VALIDAT, cel mult 3 pe acțiune (raport, 6.4)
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

            // recunoașterea nu se modifică; se poate doar revoca (CC-S3)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_recunoastere_bu BEFORE UPDATE ON recunoastere FOR EACH ROW
                BEGIN
                    IF NEW.id <> OLD.id OR NEW.inscriere_id <> OLD.inscriere_id OR NEW.voluntar_id <> OLD.voluntar_id
                       OR NOT (NEW.mesaj <=> OLD.mesaj) OR NEW.procent <> OLD.procent
                       OR NEW.acordata_la <> OLD.acordata_la OR NEW.expira_la <> OLD.expira_la
                       OR (OLD.revocata = 1 AND NEW.revocata = 0) THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'O recunoaștere nu se modifică; se poate doar revoca';
                    END IF;
                END
                """);

            // istoric imuabil (raport, 6.5)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_recunoastere_bd BEFORE DELETE ON recunoastere FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'O recunoaștere nu se șterge; se poate doar revoca'
                """);

            // boost-ul nu se aplică participării din care provine, nici revocat, nici după expirare (raport, 6.4)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_folosire_boost_bi BEFORE INSERT ON folosire_boost FOR EACH ROW
                BEGIN
                    DECLARE v_inscriere CHAR(36);
                    DECLARE v_expira DATETIME(6);
                    DECLARE v_revocata TINYINT;
                    DECLARE v_inceput DATETIME(6);
                    DECLARE v_motiv VARCHAR(20);

                    SELECT inscriere_id, expira_la, revocata INTO v_inscriere, v_expira, v_revocata
                    FROM recunoastere WHERE id = NEW.recunoastere_id;

                    IF v_inscriere = NEW.inscriere_id THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Boost-ul nu se aplică participării la care a fost primit';
                    END IF;

                    IF v_revocata = 1 THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Boost-ul a fost revocat';
                    END IF;

                    SELECT a.inceput INTO v_inceput
                    FROM inscriere i JOIN actiune a ON a.id = i.actiune_id
                    WHERE i.id = NEW.inscriere_id;

                    IF v_inceput > v_expira THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Boost-ul era expirat la data acțiunii';
                    END IF;

                    SELECT motiv INTO v_motiv FROM tranzactie_puncte WHERE id = NEW.tranzactie_id;

                    IF v_motiv IS NULL OR v_motiv <> 'BONUS_RECUNOASTERE' THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Folosirea unui boost trebuie legată de o tranzacție BONUS_RECUNOASTERE';
                    END IF;
                END
                """);

            // folosirea unui boost e istoric imuabil (CC-S2)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_folosire_boost_bu BEFORE UPDATE ON folosire_boost FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Folosirea unui boost nu se modifică'
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER t_folosire_boost_bd BEFORE DELETE ON folosire_boost FOR EACH ROW
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Folosirea unui boost nu se șterge'
                """);

            // feedback doar pentru o participare VALIDAT, în cel mult 14 zile de la validare (3.5.9)
            migrationBuilder.Sql("""
                CREATE TRIGGER t_feedback_bi BEFORE INSERT ON feedback FOR EACH ROW
                BEGIN
                    DECLARE v_status VARCHAR(20);
                    DECLARE v_validata DATETIME(6);

                    SELECT i.status, a.validata_la INTO v_status, v_validata
                    FROM inscriere i JOIN actiune a ON a.id = i.actiune_id
                    WHERE i.id = NEW.inscriere_id;

                    IF v_status IS NULL OR v_status <> 'VALIDAT' THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Feedback-ul se dă doar pentru o participare validată';
                    END IF;

                    IF v_validata IS NULL OR UTC_TIMESTAMP(6) > v_validata + INTERVAL 14 DAY THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Feedback-ul se dă în cel mult 14 zile de la validare';
                    END IF;
                END
                """);

            // o evaluare nu se modifică; administratorul poate doar ascunde comentariul
            migrationBuilder.Sql("""
                CREATE TRIGGER t_feedback_bu BEFORE UPDATE ON feedback FOR EACH ROW
                BEGIN
                    IF NEW.id <> OLD.id OR NEW.inscriere_id <> OLD.inscriere_id OR NEW.nota <> OLD.nota
                       OR NOT (NEW.comentariu <=> OLD.comentariu) OR NEW.creat_la <> OLD.creat_la THEN
                        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'O evaluare nu se modifică; se poate doar ascunde comentariul';
                    END IF;
                END
                """);

            // boost-urile nefolosite, nerevocate și neexpirate azi (raport, 6.6)
            migrationBuilder.Sql("""
                CREATE VIEW v_boost_disponibil AS
                SELECT r.id AS recunoastere_id, r.voluntar_id, r.inscriere_id, r.procent, r.acordata_la, r.expira_la
                FROM recunoastere r
                WHERE r.revocata = 0
                  AND r.expira_la > UTC_TIMESTAMP(6)
                  AND NOT EXISTS (SELECT 1 FROM folosire_boost f WHERE f.recunoastere_id = r.id)
                """);

            // clasamentul regiunilor (3.5.8): XP în ultimele 30 de zile la 100 000 de locuitori; kg pentru butoiul regiunii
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

            // scorul și rangul coordonatorului (3.5.9), pe ultimele 90 de zile
            migrationBuilder.Sql("""
                CREATE VIEW v_scor_coordonator AS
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // view-urile și triggerele înaintea tabelelor de care depind
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_scor_coordonator;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_clasament_regiuni;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS v_boost_disponibil;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_feedback_bu;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_feedback_bi;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_folosire_boost_bd;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_folosire_boost_bu;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_folosire_boost_bi;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_recunoastere_bd;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_recunoastere_bu;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS t_recunoastere_bi;");

            migrationBuilder.DropTable(
                name: "feedback");

            migrationBuilder.DropTable(
                name: "folosire_boost");

            migrationBuilder.DropTable(
                name: "insigna_obtinuta");

            migrationBuilder.DropTable(
                name: "notificare");

            migrationBuilder.DropTable(
                name: "recunoastere");

            migrationBuilder.DropTable(
                name: "insigna");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_tranzactie_puncte_id_inscriere_id_utilizator_id",
                table: "tranzactie_puncte");

            migrationBuilder.DropIndex(
                name: "ix_tranzactie_puncte_utilizator_id_creata_la",
                table: "tranzactie_puncte");

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 1,
                column: "populatie",
                value: null);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 2,
                column: "populatie",
                value: null);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 3,
                column: "populatie",
                value: null);

            migrationBuilder.UpdateData(
                table: "regiune",
                keyColumn: "id",
                keyValue: 4,
                column: "populatie",
                value: null);
        }
    }
}