using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Entities.Vederi;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Infrastructure.Persistence;

// IdentityUserContext = Identity fără tabele de roluri (rolul e coloană pe utilizator).
// Implementează IGreenLootDbContext, interfața prin care serviciile din Application accesează datele.
public class GreenLootDbContext : IdentityUserContext<ApplicationUser, Guid>, IGreenLootDbContext
{
    public GreenLootDbContext(DbContextOptions<GreenLootDbContext> options) : base(options)
    {
    }

    public DbSet<Regiune> Regiuni => Set<Regiune>();
    public DbSet<Oras> Orase => Set<Oras>();
    public DbSet<Institutie> Institutii => Set<Institutie>();
    public DbSet<ProfilVoluntar> ProfiluriVoluntar => Set<ProfilVoluntar>();
    public DbSet<ProfilCoordonator> ProfiluriCoordonator => Set<ProfilCoordonator>();
    public DbSet<Material> Materiale => Set<Material>();
    public DbSet<Actiune> Actiuni => Set<Actiune>();
    public DbSet<ActiuneMaterial> ActiuniMateriale => Set<ActiuneMaterial>();
    public DbSet<Inscriere> Inscrieri => Set<Inscriere>();

    public DbSet<Cantitate> Cantitati => Set<Cantitate>();
    public DbSet<JurnalAudit> JurnalAudit => Set<JurnalAudit>();

    public DbSet<Nivel> Niveluri => Set<Nivel>();
    public DbSet<ParametruGamificare> ParametriGamificare => Set<ParametruGamificare>();
    public DbSet<TranzactiePuncte> TranzactiiPuncte => Set<TranzactiePuncte>();

    public DbSet<Insigna> Insigne => Set<Insigna>();
    public DbSet<InsignaObtinuta> InsigneObtinute => Set<InsignaObtinuta>();
    public DbSet<Recunoastere> Recunoasteri => Set<Recunoastere>();
    public DbSet<FolosireBoost> FolosiriBoost => Set<FolosireBoost>();
    public DbSet<Feedback> Feedbackuri => Set<Feedback>();
    public DbSet<Notificare> Notificari => Set<Notificare>();

    public DbSet<BoostDisponibil> BoosturiDisponibile => Set<BoostDisponibil>();
    public DbSet<ScorCoordonator> ScoruriCoordonatori => Set<ScorCoordonator>();
    public DbSet<ClasamentRegiune> ClasamentRegiuni => Set<ClasamentRegiune>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // obligatoriu primul: configurează tabelele Identity
        base.OnModelCreating(b);

        // Numele coloanelor sunt generate în snake_case (UseSnakeCaseNamingConvention),
        // de aceea în CHECK-uri apar ca în raport: nr_locuri, validata_la etc.

        
        b.Entity<ApplicationUser>(e =>
        {
            e.ToTable("utilizator", t =>
            {
                t.HasCheckConstraint("ck_utilizator_rol", "rol IN ('VOLUNTAR','COORDONATOR','ADMIN','SISTEM')");
                t.HasCheckConstraint("ck_utilizator_status", "status IN ('ACTIV','SUSPENDAT','STERS')");
            });
            e.Property(u => u.Nume).HasMaxLength(60).IsRequired();
            e.Property(u => u.Prenume).HasMaxLength(60).IsRequired();
            e.Property(u => u.Rol).HasConversion<string>().HasMaxLength(20);
            e.Property(u => u.Status).HasConversion<string>().HasMaxLength(20);

            // (id, rol) unic: ținta cheilor compuse din profiluri; rolul unui cont nu se mai poate schimba
            e.HasAlternateKey(u => new { u.Id, u.Rol });

            e.HasOne<Oras>().WithMany()
                .HasForeignKey(u => u.OrasId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<IdentityUserClaim<Guid>>().ToTable("utilizator_claim");
        b.Entity<IdentityUserLogin<Guid>>().ToTable("utilizator_login");
        b.Entity<IdentityUserToken<Guid>>().ToTable("utilizator_token");

       
        b.Entity<Regiune>(e =>
        {
            e.ToTable("regiune", t =>
            {
                t.HasCheckConstraint("ck_regiune_populatie", "populatie IS NULL OR populatie > 0");
                t.HasCheckConstraint("ck_regiune_obiectiv", "obiectiv_kg_anual IS NULL OR obiectiv_kg_anual > 0");
            });
            e.Property(r => r.Nume).HasMaxLength(60).IsRequired();
        });

        b.Entity<Oras>(e =>
        {
            e.ToTable("oras");
            e.Property(o => o.Nume).HasMaxLength(80).IsRequired();
            e.Property(o => o.Lat).HasPrecision(9, 6);
            e.Property(o => o.Lng).HasPrecision(9, 6);
            e.HasOne(o => o.Regiune).WithMany(r => r.Orase)
                .HasForeignKey(o => o.RegiuneId)
                .OnDelete(DeleteBehavior.Restrict);
        });

       
        b.Entity<Institutie>(e =>
        {
            e.ToTable("institutie");
            e.Property(i => i.Denumire).HasMaxLength(200).IsRequired();
            e.Property(i => i.Cui).HasMaxLength(15).IsRequired();
            e.HasIndex(i => i.Cui).IsUnique();
            e.Property(i => i.EmailContact).HasMaxLength(120);
        });

        b.Entity<ProfilVoluntar>(e =>
        {
            e.ToTable("profil_voluntar", t =>
                t.HasCheckConstraint("ck_profil_voluntar_rol", "rol = 'VOLUNTAR'"));
            e.HasKey(p => p.UtilizatorId);
            e.Property(p => p.Rol).HasConversion<string>().HasMaxLength(20);

            // cheie străină compusă (utilizator_id, rol) -> utilizator(id, rol)
            e.HasOne<ApplicationUser>().WithOne()
                .HasForeignKey<ProfilVoluntar>(p => new { p.UtilizatorId, p.Rol })
                .HasPrincipalKey<ApplicationUser>(u => new { u.Id, u.Rol })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ProfilCoordonator>(e =>
        {
            e.ToTable("profil_coordonator", t =>
            {
                t.HasCheckConstraint("ck_profil_coordonator_rol", "rol = 'COORDONATOR'");
                t.HasCheckConstraint("ck_profil_coordonator_status",
                    "status_cerere IN ('IN_ASTEPTARE','APROBAT','RESPINS')");
                t.HasCheckConstraint("ck_profil_coordonator_aprobat",
                    "status_cerere <> 'APROBAT' OR aprobat_de_id IS NOT NULL");
            });
            e.HasKey(p => p.UtilizatorId);
            e.Property(p => p.Rol).HasConversion<string>().HasMaxLength(20);
            e.Property(p => p.StatusCerere).HasConversion<string>().HasMaxLength(20);
            // permisiunea de a publica fără moderare lipsește până când i-o dă administratorul: coloana e NOT NULL, cu implicit false
            e.Property(p => p.PoatePublicaDirect).HasDefaultValue(false);

            e.HasOne<ApplicationUser>().WithOne()
                .HasForeignKey<ProfilCoordonator>(p => new { p.UtilizatorId, p.Rol })
                .HasPrincipalKey<ApplicationUser>(u => new { u.Id, u.Rol })
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(p => p.Institutie).WithMany()
                .HasForeignKey(p => p.InstitutieId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(p => p.AprobatDeId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Restrict);
        });

       
        b.Entity<Material>(e =>
        {
            e.ToTable("material");
            e.Property(m => m.Denumire).HasMaxLength(100).IsRequired();
            e.Property(m => m.CuloareFrunza).HasMaxLength(7);
        });

        b.Entity<Actiune>(e =>
        {
            e.ToTable("actiune", t =>
            {
                t.HasCheckConstraint("ck_actiune_interval", "sfarsit > inceput");
                t.HasCheckConstraint("ck_actiune_locuri", "nr_locuri > 0");
                t.HasCheckConstraint("ck_actiune_raza", "raza_checkin_m > 0");
                t.HasCheckConstraint("ck_actiune_motiv_anulare",
    "motiv_anulare IN ('METEO','FORTA_MAJORA','ALTUL')");
                t.HasCheckConstraint("ck_actiune_anulata",
                    "(status = 'ANULATA') = (anulata_la IS NOT NULL) AND (status = 'ANULATA') = (motiv_anulare IS NOT NULL)");
                t.HasCheckConstraint("ck_actiune_status",
                    "status IN ('PROPUSA','APROBATA','RESPINSA','ANULATA','DESFASURATA','VALIDATA','NEVALIDATA')");
                t.HasCheckConstraint("ck_actiune_validata", "status <> 'VALIDATA' OR validata_la IS NOT NULL");
            });
            // textele au lungime maximă și în baza de date, aceeași pe care o verifică cererile (SEC-05):
            // fără ea, un text de orice lungime ajungea într-o coloană longtext și se trimitea mai departe întreg
            e.Property(a => a.Titlu).HasMaxLength(200).IsRequired();
            e.Property(a => a.Descriere).HasMaxLength(2000).IsRequired();
            e.Property(a => a.Instructiuni).HasMaxLength(2000);
            e.Property(a => a.Echipament).HasMaxLength(2000);
            e.Property(a => a.Tinuta).HasMaxLength(2000);
            e.Property(a => a.Slug).HasMaxLength(220).IsRequired();
            e.HasIndex(a => a.Slug).IsUnique();
            e.Property(a => a.SecretQr).HasMaxLength(64).IsRequired();
            e.Property(a => a.Lat).HasPrecision(9, 6);
            e.Property(a => a.Lng).HasPrecision(9, 6);
            e.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(a => a.MotivAnulare).HasConversion<string>().HasMaxLength(20);
            // index pentru căutare (6.6)
            e.HasIndex(a => new { a.OrasId, a.Status, a.Inceput });
            // jobul de statusuri caută după status și sfârșit, sub FOR UPDATE (CR-3.1);
            // al doilea susține lista publică, după status și început
            e.HasIndex(a => new { a.Status, a.Sfarsit });
            e.HasIndex(a => new { a.Status, a.Inceput });

            e.HasOne(a => a.Coordonator).WithMany(c => c.Actiuni)
                .HasForeignKey(a => a.CoordonatorId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(a => a.Oras).WithMany()
                .HasForeignKey(a => a.OrasId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ActiuneMaterial>(e =>
        {
            e.ToTable("actiune_material");
            e.HasKey(am => new { am.ActiuneId, am.MaterialId });
            e.HasOne(am => am.Actiune).WithMany(a => a.Materiale)
                .HasForeignKey(am => am.ActiuneId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(am => am.Material).WithMany()
                .HasForeignKey(am => am.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        
        b.Entity<Inscriere>(e =>
        {
            e.ToTable("inscriere", t =>
            {
                t.HasCheckConstraint("ck_inscriere_status",
                    "status IN ('INSCRIS','RETRAS','PREZENT_NEVALIDAT','VALIDAT','ABSENT','ANULAT')");
                t.HasCheckConstraint("ck_inscriere_retras", "status <> 'RETRAS' OR retras_la IS NOT NULL");
                t.HasCheckConstraint("ck_inscriere_validat", "status <> 'VALIDAT' OR ore_validate IS NOT NULL");
                t.HasCheckConstraint("ck_inscriere_ore", "ore_validate IS NULL OR ore_validate > 0");
            });
            e.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(i => i.CheckinLat).HasPrecision(9, 6);
            e.Property(i => i.CheckinLng).HasPrecision(9, 6);
            e.Property(i => i.OreValidate).HasPrecision(3, 1);

            // un voluntar se înscrie o singură dată la o acțiune
            e.HasIndex(i => new { i.ActiuneId, i.VoluntarId }).IsUnique();
            // lista 'Acțiunile mele' (6.6)
            e.HasIndex(i => i.VoluntarId);
            // (id, voluntar_id) unic: ținta cheii străine compuse din tranzactie_puncte (raport, 6.3)
            e.HasAlternateKey(i => new { i.Id, i.VoluntarId });

            e.HasOne(i => i.Actiune).WithMany(a => a.Inscrieri)
                .HasForeignKey(i => i.ActiuneId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(i => i.Voluntar).WithMany(v => v.Inscrieri)
                .HasForeignKey(i => i.VoluntarId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Cantitate>(e =>
        {
            e.ToTable("cantitate", t => t.HasCheckConstraint("ck_cantitate_kg", "kg >= 0"));
            e.Property(c => c.Kg).HasPrecision(7, 2);
            e.HasIndex(c => new { c.ActiuneId, c.MaterialId }).IsUnique();

            e.HasOne(c => c.Actiune).WithMany(a => a.Cantitati)
                .HasForeignKey(c => c.ActiuneId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Material).WithMany()
                .HasForeignKey(c => c.MaterialId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<JurnalAudit>(e =>
        {
            e.ToTable("jurnal_audit");
            e.Property(j => j.Operatie).HasMaxLength(60).IsRequired();
            e.Property(j => j.Entitate).HasMaxLength(60).IsRequired();
            e.Property(j => j.EntitateId).HasMaxLength(64).IsRequired();
            e.Property(j => j.Detalii).HasColumnType("json").IsRequired();

            // pentru „care e motivul respingerii acțiunii X”
            e.HasIndex(j => new { j.Entitate, j.EntitateId });
            // căutarea ultimei intrări a unei entități pentru o operație (InterogariJurnal, CR-3.2)
            e.HasIndex(j => new { j.Operatie, j.EntitateId });

            e.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(j => j.ActorId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Gamificare (raport, 3.5.4–3.5.5, 6.1) ----------
        b.Entity<Nivel>(e =>
        {
            e.ToTable("nivel", t => t.HasCheckConstraint("ck_nivel_xp", "xp_minim >= 0"));
            e.Property(n => n.Id).ValueGeneratedNever();
            e.Property(n => n.Nume).HasMaxLength(30).IsRequired();
            e.HasIndex(n => n.XpMinim).IsUnique();
            e.HasData(
                new Nivel { Id = 1, Nume = "Sămânță", XpMinim = 0 },
                new Nivel { Id = 2, Nume = "Răsad", XpMinim = 150 },
                new Nivel { Id = 3, Nume = "Puiet", XpMinim = 300 },
                new Nivel { Id = 4, Nume = "Copac tânăr", XpMinim = 500 },
                new Nivel { Id = 5, Nume = "Copac falnic", XpMinim = 1000 });
        });

        b.Entity<ParametruGamificare>(e =>
        {
            e.ToTable("parametru_gamificare");
            e.HasKey(x => x.Cheie);
            e.Property(x => x.Cheie).HasMaxLength(40);
            e.Property(x => x.Valoare).HasPrecision(10, 3);
            e.Property(x => x.Descriere).HasMaxLength(200).IsRequired();
            e.HasData(
                new ParametruGamificare { Cheie = "XP_BAZA", Valoare = 20m, Descriere = "XP pentru orice participare validată" },
                new ParametruGamificare { Cheie = "XP_ORA", Valoare = 10m, Descriere = "XP pentru fiecare oră validată" },
                new ParametruGamificare { Cheie = "ORE_MAX", Valoare = 6m, Descriere = "ore validate luate în calcul, cel mult, pe acțiune" },
                new ParametruGamificare { Cheie = "PAS_SERIE", Valoare = 0.1m, Descriere = "creșterea multiplicatorului pe lună de serie" },
                new ParametruGamificare { Cheie = "MULT_MAX", Valoare = 1.5m, Descriere = "multiplicatorul maxim al seriei" },
                new ParametruGamificare { Cheie = "BONUS_PRIMA", Valoare = 30m, Descriere = "prima participare validată (Primul pas)" },
                new ParametruGamificare { Cheie = "BONUS_EXPLORATOR", Valoare = 15m, Descriere = "acțiune în alt oraș decât cel de reședință" },
                new ParametruGamificare { Cheie = "BONUS_IMPACT_MIC", Valoare = 10m, Descriere = "cantitate medie pe participant de cel puțin KG_IMPACT_MIC" },
                new ParametruGamificare { Cheie = "BONUS_IMPACT_MARE", Valoare = 20m, Descriere = "cantitate medie pe participant de cel puțin KG_IMPACT_MARE" },
                new ParametruGamificare { Cheie = "KG_IMPACT_MIC", Valoare = 8m, Descriere = "kg pe participant pentru bonusul de impact mic" },
                new ParametruGamificare { Cheie = "KG_IMPACT_MARE", Valoare = 15m, Descriere = "kg pe participant pentru bonusul de impact mare" },
                new ParametruGamificare { Cheie = "KG_SUSPECT", Valoare = 60m, Descriere = "peste această cantitate pe participant nu se acordă bonus (R3)" },
                new ParametruGamificare { Cheie = "PLAFON_ZI", Valoare = 150m, Descriere = "XP maxim pentru acțiunile dintr-o zi" },
                new ParametruGamificare { Cheie = "RATA_FRUNZE", Valoare = 10m, Descriere = "Frunze = XP acordat / RATA_FRUNZE (rotunjit în jos)" },
                new ParametruGamificare { Cheie = "CAPACITATE_CONTAINER", Valoare = 100m, Descriere = "câte sticle încap în containerul SGR până se golește" },
                new ParametruGamificare { Cheie = "BOOST_PROCENT", Valoare = 10m, Descriere = "boost-ul de recunoaștere, procent din XP-ul de bază (Sprint 3)" },
                new ParametruGamificare { Cheie = "BOOST_ZILE", Valoare = 30m, Descriere = "valabilitatea boost-ului, în zile (Sprint 3)" },
                new ParametruGamificare { Cheie = "BONUS_FEEDBACK", Valoare = 5m, Descriere = "evaluarea acțiunii (Sprint 3)" });
        });

        b.Entity<TranzactiePuncte>(e =>
        {
            e.ToTable("tranzactie_puncte", t =>
            {
                t.HasCheckConstraint("ck_tranzactie_moneda", "moneda IN ('XP','FRUNZE')");
                t.HasCheckConstraint("ck_tranzactie_motiv",
                    "motiv IN ('PARTICIPARE','BONUS_PRIMA','BONUS_EXPLORATOR','BONUS_IMPACT','BONUS_RECUNOASTERE'," +
                    "'BONUS_ECHIPA','BONUS_FOTO','FEEDBACK','ANULARE')");
                // valorile negative sunt permise doar compensărilor (raport, 6.4)
                t.HasCheckConstraint("ck_tranzactie_valoare", "valoare <> 0 AND (valoare > 0 OR motiv = 'ANULARE')");
            });
            e.Property(x => x.Moneda).HasConversion<string>().HasMaxLength(10);
            e.Property(x => x.Motiv).HasConversion<string>().HasMaxLength(20);

            // tranzacția aparține voluntarului din înscrierea la care trimite
            e.HasOne(x => x.Inscriere).WithMany()
                .HasForeignKey(x => new { x.InscriereId, x.UtilizatorId })
                .HasPrincipalKey(i => new { i.Id, i.VoluntarId })
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne<ProfilVoluntar>().WithMany()
                .HasForeignKey(x => x.UtilizatorId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new { x.UtilizatorId, x.Moneda });
            // profil, plafonul zilnic și clasamente (raport, 6.6)
            e.HasIndex(x => new { x.UtilizatorId, x.CreataLa });

            // o participare primește o singură dată fiecare fel de puncte (SEC-16): două validări simultane
            // sau o reîncercare nu pot scrie de două ori aceeași tranzacție, chiar dacă verificarea din cod trece
            e.HasIndex(x => new { x.InscriereId, x.Moneda, x.Motiv }).IsUnique();

            // (id, inscriere_id, utilizator_id) unic: ținta cheii compuse din folosire_boost (raport, 6.1)
            e.HasAlternateKey(x => new { x.Id, x.InscriereId, x.UtilizatorId });
        });

        // ---------- Sprint 3: insigne, recunoașteri, feedback, notificări (raport, 3.5.6, 6.1–6.6) ----------
        b.Entity<Insigna>(e =>
        {
            e.ToTable("insigna", t =>
            {
                t.HasCheckConstraint("ck_insigna_rol", "rol_tinta IN ('VOLUNTAR','COORDONATOR')");
                t.HasCheckConstraint("ck_insigna_epic", "epic IN (1, 2)");
            });
            e.Property(x => x.Cod).HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.Cod).IsUnique();
            e.Property(x => x.Nume).HasMaxLength(60).IsRequired();
            e.Property(x => x.Descriere).HasColumnType("text").IsRequired();
            e.Property(x => x.RolTinta).HasConversion<string>().HasMaxLength(12);
            e.Property(x => x.ElementCopac).HasMaxLength(40).IsRequired();

            // catalogul din 3.5.6; „Specialist” câte una pe material (SPECIALIST_{id material})
            e.HasData(
                new Insigna { Id = 1, Cod = "PRIMUL_PAS", Nume = "Primul pas", Descriere = "Prima participare validată.", ElementCopac = "floare_alba", Epic = 1 },
                new Insigna { Id = 2, Cod = "EXPLORATOR", Nume = "Explorator", Descriere = "Participări validate în 3 orașe diferite.", ElementCopac = "fluture", Epic = 1 },
                new Insigna { Id = 3, Cod = "FIDEL", Nume = "Fidel", Descriere = "Seria lunară a ajuns la 3 luni.", ElementCopac = "cuib", Epic = 1 },
                new Insigna { Id = 4, Cod = "NEOBOSIT", Nume = "Neobosit", Descriere = "50 de ore validate.", ElementCopac = "ramura_noua", Epic = 1 },
                new Insigna { Id = 5, Cod = "APRECIAT", Nume = "Apreciat", Descriere = "3 recunoașteri de la coordonatori.", ElementCopac = "stea", Epic = 1 },
                new Insigna { Id = 6, Cod = "DE_INCREDERE", Nume = "De încredere", Descriere = "Indicele de fiabilitate cel puțin 0,9 și cel puțin 5 participări validate.", ElementCopac = "bufnita", Epic = 1 },
                new Insigna { Id = 7, Cod = "ZIUA_CURATENIEI", Nume = "Ziua Curățeniei", Descriere = "Participare validată în a treia sâmbătă din septembrie.", ElementCopac = "ghinda_aurie", Epic = 1 },
                new Insigna { Id = 8, Cod = "SPECIALIST_1", Nume = "Specialist Plastic", Descriere = "5 participări validate cu plasticul ca material principal.", ElementCopac = "frunza_mare_1", Epic = 1 },
                new Insigna { Id = 9, Cod = "SPECIALIST_2", Nume = "Specialist Hârtie și carton", Descriere = "5 participări validate cu hârtia și cartonul ca material principal.", ElementCopac = "frunza_mare_2", Epic = 1 },
                new Insigna { Id = 10, Cod = "SPECIALIST_3", Nume = "Specialist Sticlă", Descriere = "5 participări validate cu sticla ca material principal.", ElementCopac = "frunza_mare_3", Epic = 1 },
                new Insigna { Id = 11, Cod = "SPECIALIST_4", Nume = "Specialist Metal", Descriere = "5 participări validate cu metalul ca material principal.", ElementCopac = "frunza_mare_4", Epic = 1 },
                new Insigna { Id = 12, Cod = "SPECIALIST_5", Nume = "Specialist Deșeuri mixte", Descriere = "5 participări validate cu deșeurile mixte ca material principal.", ElementCopac = "frunza_mare_5", Epic = 1 },
                new Insigna { Id = 13, Cod = "COECHIPIER", Nume = "Coechipier", Descriere = "3 participări validate împreună cu Echipa Verde.", ElementCopac = "pereche_pasari", Epic = 2 },
                new Insigna { Id = 14, Cod = "OCHI_DE_FOTOGRAF", Nume = "Ochi de fotograf", Descriere = "Fotografii acceptate la 5 acțiuni.", ElementCopac = "curcubeu", Epic = 2 });
        });

        b.Entity<InsignaObtinuta>(e =>
        {
            e.ToTable("insigna_obtinuta");
            e.HasKey(x => new { x.UtilizatorId, x.InsignaId });

            e.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UtilizatorId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Cascade);
            // o insignă din catalog nu se șterge cât timp a fost acordată (raport, 6.5)
            e.HasOne(x => x.Insigna).WithMany()
                .HasForeignKey(x => x.InsignaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Recunoastere>(e =>
        {
            e.ToTable("recunoastere", t =>
            {
                t.HasCheckConstraint("ck_recunoastere_procent", "procent BETWEEN 1 AND 100");
                t.HasCheckConstraint("ck_recunoastere_expira", "expira_la > acordata_la");
            });
            e.Property(x => x.Mesaj).HasMaxLength(200);

            // o participare primește cel mult o recunoaștere
            e.HasIndex(x => x.InscriereId).IsUnique();
            // boost-urile disponibile ale unui voluntar (raport, 6.6)
            e.HasIndex(x => new { x.VoluntarId, x.ExpiraLa });
            // (id, voluntar_id) unic: ținta cheii compuse din folosire_boost
            e.HasAlternateKey(x => new { x.Id, x.VoluntarId });

            e.HasOne(x => x.Inscriere).WithMany()
                .HasForeignKey(x => new { x.InscriereId, x.VoluntarId })
                .HasPrincipalKey(i => new { i.Id, i.VoluntarId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FolosireBoost>(e =>
        {
            e.ToTable("folosire_boost");
            e.HasKey(x => new { x.RecunoastereId, x.VoluntarId });
            e.HasIndex(x => x.TranzactieId).IsUnique();
            // cel mult un boost pe participare
            e.HasIndex(x => x.InscriereId).IsUnique();

            e.HasOne(x => x.Recunoastere).WithOne()
                .HasForeignKey<FolosireBoost>(x => new { x.RecunoastereId, x.VoluntarId })
                .HasPrincipalKey<Recunoastere>(r => new { r.Id, r.VoluntarId })
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Tranzactie).WithMany()
                .HasForeignKey(x => new { x.TranzactieId, x.InscriereId, x.VoluntarId })
                .HasPrincipalKey(t => new { t.Id, t.InscriereId, t.UtilizatorId })
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Feedback>(e =>
        {
            e.ToTable("feedback", t => t.HasCheckConstraint("ck_feedback_nota", "nota BETWEEN 1 AND 5"));
            e.Property(x => x.Comentariu).HasMaxLength(1000);
            e.HasIndex(x => x.InscriereId).IsUnique();

            e.HasOne(x => x.Inscriere).WithMany()
                .HasForeignKey(x => x.InscriereId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Notificare>(e =>
        {
            e.ToTable("notificare");
            e.Property(x => x.Tip).HasMaxLength(40).IsRequired();
            // mesajele sunt scurte (titlul acțiunii + un text fix); cel mai lung e anunțul către înscriși,
            // de până la 500 de caractere plus titlul, deci limita nu taie niciun mesaj scris de aplicație
            e.Property(x => x.Mesaj).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Link).HasMaxLength(500);
            // clopoțelul: ultimele notificări ale utilizatorului
            e.HasIndex(x => new { x.UtilizatorId, x.Citita, x.CreataLa });

            e.HasOne<ApplicationUser>().WithMany()
                .HasForeignKey(x => x.UtilizatorId)
                .HasPrincipalKey(u => u.Id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- view-uri (raport, 6.6), create prin SQL în migrare; EF nu le generează ----------
        b.Entity<BoostDisponibil>(e =>
        {
            e.HasNoKey();
            e.ToView("v_boost_disponibil");
        });

        b.Entity<ScorCoordonator>(e =>
        {
            e.HasNoKey();
            e.ToView("v_scor_coordonator");
            e.Property(x => x.Rang).HasConversion<string>();
        });

        b.Entity<ClasamentRegiune>(e =>
        {
            e.HasNoKey();
            e.ToView("v_clasament_regiuni");
            e.Property(x => x.Xp30Zile).HasColumnName("xp_30_zile");
            e.Property(x => x.Voluntari30Zile).HasColumnName("voluntari_30_zile");
            e.Property(x => x.Kg12Luni).HasColumnName("kg_12_luni");
            e.Property(x => x.Actiuni12Luni).HasColumnName("actiuni_12_luni");
            e.Property(x => x.Voluntari12Luni).HasColumnName("voluntari_12_luni");
        });


        b.Entity<Regiune>().HasData(
            // populația aproximativă (recensământul 2021), pentru clasamentul per capita (3.5.8)
            // județele fiecărei regiuni sunt în client/public/harta/regiuni.geojson ('judete')
            new Regiune { Id = 1, Nume = "Muntenia", Populatie = 5_800_000 },
            new Regiune { Id = 2, Nume = "Oltenia", Populatie = 1_870_000 },
            new Regiune { Id = 3, Nume = "Sudul Transilvaniei", Populatie = 2_110_000 },
            new Regiune { Id = 4, Nume = "Dobrogea", Populatie = 850_000 }
        );

        b.Entity<Oras>().HasData(
            new Oras { Id = 1, RegiuneId = 1, Nume = "București", Lat = 44.426800m, Lng = 26.102500m },
            new Oras { Id = 2, RegiuneId = 1, Nume = "Ploiești", Lat = 44.941900m, Lng = 26.022500m },
            new Oras { Id = 3, RegiuneId = 1, Nume = "Pitești", Lat = 44.856500m, Lng = 24.869200m },
            new Oras { Id = 4, RegiuneId = 2, Nume = "Craiova", Lat = 44.330200m, Lng = 23.794900m },
            new Oras { Id = 5, RegiuneId = 2, Nume = "Râmnicu Vâlcea", Lat = 45.099700m, Lng = 24.369300m },
            new Oras { Id = 6, RegiuneId = 3, Nume = "Sibiu", Lat = 45.798300m, Lng = 24.125600m },
            new Oras { Id = 7, RegiuneId = 3, Nume = "Brașov", Lat = 45.642700m, Lng = 25.588700m },
            new Oras { Id = 8, RegiuneId = 4, Nume = "Constanța", Lat = 44.159800m, Lng = 28.634800m },
            new Oras { Id = 9, RegiuneId = 4, Nume = "Tulcea", Lat = 45.171600m, Lng = 28.791400m }
        );

        // culorile din 3.5.5
        b.Entity<Material>().HasData(
            new Material { Id = 1, Denumire = "Plastic", CuloareFrunza = "#F2C94C" },
            new Material { Id = 2, Denumire = "Hârtie și carton", CuloareFrunza = "#2F80ED" },
            new Material { Id = 3, Denumire = "Sticlă", CuloareFrunza = "#27AE60" },
            new Material { Id = 4, Denumire = "Metal", CuloareFrunza = "#9E9E9E" },
            new Material { Id = 5, Denumire = "Deșeuri mixte", CuloareFrunza = "#8D6E63" }
        );
    }
}
