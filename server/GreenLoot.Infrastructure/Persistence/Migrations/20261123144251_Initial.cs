using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace GreenLoot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "institutie",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    denumire = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    cui = table.Column<string>(type: "varchar(15)", maxLength: 15, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    acreditata = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    email_contact = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_institutie", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "material",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    denumire = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    culoare_frunza = table.Column<string>(type: "varchar(7)", maxLength: 7, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_material", x => x.id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "regiune",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    nume = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    populatie = table.Column<int>(type: "int", nullable: true),
                    activa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_regiune", x => x.id);
                    table.CheckConstraint("ck_regiune_populatie", "populatie IS NULL OR populatie > 0");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "oras",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    regiune_id = table.Column<int>(type: "int", nullable: false),
                    nume = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    lat = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    lng = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_oras", x => x.id);
                    table.ForeignKey(
                        name: "fk_oras_regiune_regiune_id",
                        column: x => x.regiune_id,
                        principalTable: "regiune",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "utilizator",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    nume = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    prenume = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    rol = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    oras_id = table.Column<int>(type: "int", nullable: false),
                    consimtamant_la = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    creat_la = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    user_name = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    normalized_user_name = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    email = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    normalized_email = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    email_confirmed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    password_hash = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    security_stamp = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    concurrency_stamp = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    phone_number = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    phone_number_confirmed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    two_factor_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    lockout_end = table.Column<DateTimeOffset>(type: "datetime(6)", nullable: true),
                    lockout_enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    access_failed_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_utilizator", x => x.id);
                    table.UniqueConstraint("ak_utilizator_id_rol", x => new { x.id, x.rol });
                    table.CheckConstraint("ck_utilizator_rol", "rol IN ('VOLUNTAR','COORDONATOR','ADMIN','SISTEM')");
                    table.CheckConstraint("ck_utilizator_status", "status IN ('ACTIV','SUSPENDAT','STERS')");
                    table.ForeignKey(
                        name: "fk_utilizator_orase_oras_id",
                        column: x => x.oras_id,
                        principalTable: "oras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "profil_coordonator",
                columns: table => new
                {
                    utilizator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    rol = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    institutie_id = table.Column<int>(type: "int", nullable: false),
                    status_cerere = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    aprobat_de_id = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profil_coordonator", x => x.utilizator_id);
                    table.CheckConstraint("ck_profil_coordonator_aprobat", "status_cerere <> 'APROBAT' OR aprobat_de_id IS NOT NULL");
                    table.CheckConstraint("ck_profil_coordonator_rol", "rol = 'COORDONATOR'");
                    table.CheckConstraint("ck_profil_coordonator_status", "status_cerere IN ('IN_ASTEPTARE','APROBAT','RESPINS')");
                    table.ForeignKey(
                        name: "fk_profil_coordonator_institutie_institutie_id",
                        column: x => x.institutie_id,
                        principalTable: "institutie",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_profil_coordonator_utilizator_aprobat_de_id",
                        column: x => x.aprobat_de_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_profil_coordonator_utilizator_utilizator_id_rol",
                        columns: x => new { x.utilizator_id, x.rol },
                        principalTable: "utilizator",
                        principalColumns: new[] { "id", "rol" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "profil_voluntar",
                columns: table => new
                {
                    utilizator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    rol = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_profil_voluntar", x => x.utilizator_id);
                    table.CheckConstraint("ck_profil_voluntar_rol", "rol = 'VOLUNTAR'");
                    table.ForeignKey(
                        name: "fk_profil_voluntar_utilizator_utilizator_id_rol",
                        columns: x => new { x.utilizator_id, x.rol },
                        principalTable: "utilizator",
                        principalColumns: new[] { "id", "rol" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "utilizator_claim",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    user_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    claim_type = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    claim_value = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_utilizator_claim", x => x.id);
                    table.ForeignKey(
                        name: "fk_utilizator_claim_utilizator_user_id",
                        column: x => x.user_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "utilizator_login",
                columns: table => new
                {
                    login_provider = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    provider_key = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    provider_display_name = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    user_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_utilizator_login", x => new { x.login_provider, x.provider_key });
                    table.ForeignKey(
                        name: "fk_utilizator_login_utilizator_user_id",
                        column: x => x.user_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "utilizator_token",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    login_provider = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    name = table.Column<string>(type: "varchar(255)", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    value = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_utilizator_token", x => new { x.user_id, x.login_provider, x.name });
                    table.ForeignKey(
                        name: "fk_utilizator_token_utilizator_user_id",
                        column: x => x.user_id,
                        principalTable: "utilizator",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "actiune",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    coordonator_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    oras_id = table.Column<int>(type: "int", nullable: false),
                    titlu = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    descriere = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    instructiuni = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    echipament = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    tinuta = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    lat = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    lng = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: false),
                    raza_checkin_m = table.Column<int>(type: "int", nullable: false),
                    inceput = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    sfarsit = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    nr_locuri = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    slug = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    secret_qr = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    validata_la = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    creata_la = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_actiune", x => x.id);
                    table.CheckConstraint("ck_actiune_interval", "sfarsit > inceput");
                    table.CheckConstraint("ck_actiune_locuri", "nr_locuri > 0");
                    table.CheckConstraint("ck_actiune_raza", "raza_checkin_m > 0");
                    table.CheckConstraint("ck_actiune_status", "status IN ('PROPUSA','APROBATA','RESPINSA','ANULATA','DESFASURATA','VALIDATA','NEVALIDATA')");
                    table.CheckConstraint("ck_actiune_validata", "status <> 'VALIDATA' OR validata_la IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_actiune_oras_oras_id",
                        column: x => x.oras_id,
                        principalTable: "oras",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_actiune_profil_coordonator_coordonator_id",
                        column: x => x.coordonator_id,
                        principalTable: "profil_coordonator",
                        principalColumn: "utilizator_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "actiune_material",
                columns: table => new
                {
                    actiune_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    material_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_actiune_material", x => new { x.actiune_id, x.material_id });
                    table.ForeignKey(
                        name: "fk_actiune_material_actiune_actiune_id",
                        column: x => x.actiune_id,
                        principalTable: "actiune",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_actiune_material_material_material_id",
                        column: x => x.material_id,
                        principalTable: "material",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "inscriere",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    actiune_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    voluntar_id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    inscris_la = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    retras_la = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    checkin_la = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    checkin_lat = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    checkin_lng = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    ore_validate = table.Column<decimal>(type: "decimal(3,1)", precision: 3, scale: 1, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inscriere", x => x.id);
                    table.CheckConstraint("ck_inscriere_ore", "ore_validate IS NULL OR ore_validate > 0");
                    table.CheckConstraint("ck_inscriere_retras", "status <> 'RETRAS' OR retras_la IS NOT NULL");
                    table.CheckConstraint("ck_inscriere_status", "status IN ('INSCRIS','RETRAS','PREZENT_NEVALIDAT','VALIDAT','ABSENT','ANULAT')");
                    table.CheckConstraint("ck_inscriere_validat", "status <> 'VALIDAT' OR ore_validate IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_inscriere_actiune_actiune_id",
                        column: x => x.actiune_id,
                        principalTable: "actiune",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_inscriere_profil_voluntar_voluntar_id",
                        column: x => x.voluntar_id,
                        principalTable: "profil_voluntar",
                        principalColumn: "utilizator_id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "material",
                columns: new[] { "id", "culoare_frunza", "denumire" },
                values: new object[,]
                {
                    { 1, "#F2C94C", "Plastic" },
                    { 2, "#2F80ED", "Hârtie și carton" },
                    { 3, "#27AE60", "Sticlă" },
                    { 4, "#9E9E9E", "Metal" },
                    { 5, "#8D6E63", "Deșeuri mixte" }
                });

            migrationBuilder.InsertData(
                table: "regiune",
                columns: new[] { "id", "activa", "nume", "populatie" },
                values: new object[,]
                {
                    { 1, true, "Muntenia", null },
                    { 2, true, "Oltenia", null },
                    { 3, true, "Sudul Transilvaniei", null },
                    { 4, true, "Dobrogea", null }
                });

            migrationBuilder.InsertData(
                table: "oras",
                columns: new[] { "id", "lat", "lng", "nume", "regiune_id" },
                values: new object[,]
                {
                    { 1, 44.426800m, 26.102500m, "București", 1 },
                    { 2, 44.941900m, 26.022500m, "Ploiești", 1 },
                    { 3, 44.856500m, 24.869200m, "Pitești", 1 },
                    { 4, 44.330200m, 23.794900m, "Craiova", 2 },
                    { 5, 45.099700m, 24.369300m, "Râmnicu Vâlcea", 2 },
                    { 6, 45.798300m, 24.125600m, "Sibiu", 3 },
                    { 7, 45.642700m, 25.588700m, "Brașov", 3 },
                    { 8, 44.159800m, 28.634800m, "Constanța", 4 },
                    { 9, 45.171600m, 28.791400m, "Tulcea", 4 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_actiune_coordonator_id",
                table: "actiune",
                column: "coordonator_id");

            migrationBuilder.CreateIndex(
                name: "ix_actiune_oras_id_status_inceput",
                table: "actiune",
                columns: new[] { "oras_id", "status", "inceput" });

            migrationBuilder.CreateIndex(
                name: "ix_actiune_slug",
                table: "actiune",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_actiune_material_material_id",
                table: "actiune_material",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "ix_inscriere_actiune_id_voluntar_id",
                table: "inscriere",
                columns: new[] { "actiune_id", "voluntar_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inscriere_voluntar_id",
                table: "inscriere",
                column: "voluntar_id");

            migrationBuilder.CreateIndex(
                name: "ix_institutie_cui",
                table: "institutie",
                column: "cui",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_oras_regiune_id",
                table: "oras",
                column: "regiune_id");

            migrationBuilder.CreateIndex(
                name: "ix_profil_coordonator_aprobat_de_id",
                table: "profil_coordonator",
                column: "aprobat_de_id");

            migrationBuilder.CreateIndex(
                name: "ix_profil_coordonator_institutie_id",
                table: "profil_coordonator",
                column: "institutie_id");

            migrationBuilder.CreateIndex(
                name: "ix_profil_coordonator_utilizator_id_rol",
                table: "profil_coordonator",
                columns: new[] { "utilizator_id", "rol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_profil_voluntar_utilizator_id_rol",
                table: "profil_voluntar",
                columns: new[] { "utilizator_id", "rol" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "utilizator",
                column: "normalized_email");

            migrationBuilder.CreateIndex(
                name: "ix_utilizator_oras_id",
                table: "utilizator",
                column: "oras_id");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "utilizator",
                column: "normalized_user_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_utilizator_claim_user_id",
                table: "utilizator_claim",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_utilizator_login_user_id",
                table: "utilizator_login",
                column: "user_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "actiune_material");

            migrationBuilder.DropTable(
                name: "inscriere");

            migrationBuilder.DropTable(
                name: "utilizator_claim");

            migrationBuilder.DropTable(
                name: "utilizator_login");

            migrationBuilder.DropTable(
                name: "utilizator_token");

            migrationBuilder.DropTable(
                name: "material");

            migrationBuilder.DropTable(
                name: "actiune");

            migrationBuilder.DropTable(
                name: "profil_voluntar");

            migrationBuilder.DropTable(
                name: "profil_coordonator");

            migrationBuilder.DropTable(
                name: "institutie");

            migrationBuilder.DropTable(
                name: "utilizator");

            migrationBuilder.DropTable(
                name: "oras");

            migrationBuilder.DropTable(
                name: "regiune");
        }
    }
}
