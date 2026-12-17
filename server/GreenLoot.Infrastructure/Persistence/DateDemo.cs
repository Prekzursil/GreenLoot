using System.Security.Cryptography;
using System.Text;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Persistence;

// Date demonstrative (D1): conturi pentru fiecare rol, instituții și acțiuni.
// Rulează la pornirea API-ului, când seeding-ul e pornit (Demo:Seed), și doar dacă baza de date nu are încă un ADMIN.
// Toate conturile demo (în afară de SISTEM) au parola din Demo:Parola: nu există nicio parolă implicită.
public static class DateDemo
{
    // cheia din configurare pentru parola conturilor demo (în container: variabila de mediu Demo__Parola)
    public const string CheieParola = "Demo:Parola";

    public static async Task InitializeazaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var useri = services.GetRequiredService<UserManager<ApplicationUser>>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DateDemo));

        if (await db.Users.AnyAsync(u => u.Rol == RolUtilizator.ADMIN))
        {
            return;
        }

        var parola = ParolaConturilorDemo(services);

        // cu EnableRetryOnFailure, o tranzacție proprie trebuie rulată prin strategia de reîncercare
        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await db.Database.BeginTransactionAsync();

            // ---------- Conturi ----------
            var admin = await CreeazaContAsync(useri, "admin@greenloot.test", "Admin", "GreenLoot",
                RolUtilizator.ADMIN, orasId: 1, parola);

            // contul tehnic pentru operațiile automate (jurnal, joburi); nu are parolă, deci nu se poate autentifica
            await ContTehnic.AsiguraAsync(services);

            var coord1 = await CreeazaContAsync(useri, "coordonator@greenloot.test", "Mihai", "Ionescu",
                RolUtilizator.COORDONATOR, orasId: 1, parola);
            var coord2 = await CreeazaContAsync(useri, "coordonator2@greenloot.test", "Elena", "Dumitrescu",
                RolUtilizator.COORDONATOR, orasId: 4, parola);
            var coord3 = await CreeazaContAsync(useri, "coordonator3@greenloot.test", "Andrei", "Stan",
                RolUtilizator.COORDONATOR, orasId: 6, parola);

            var voluntar = await CreeazaContAsync(useri, "voluntar@greenloot.test", "Ana", "Popescu",
                RolUtilizator.VOLUNTAR, orasId: 1, parola);

            // ---------- Instituții ----------
            var verdeUrban = new Institutie
            {
                Denumire = "Asociația Verde Urban", Cui = "DEMO0000001", Acreditata = true,
                EmailContact = "contact@verdeurban.test"
            };
            var olteniaCurata = new Institutie
            {
                Denumire = "Oltenia Curată", Cui = "DEMO0000002", Acreditata = true,
                EmailContact = "contact@olteniacurata.test"
            };
            var sibiuVerde = new Institutie
            {
                Denumire = "Sibiu Verde", Cui = "DEMO0000003", Acreditata = false,
                EmailContact = "contact@sibiuverde.test"
            };
            db.Institutii.AddRange(verdeUrban, olteniaCurata, sibiuVerde);
            await db.SaveChangesAsync();

            // ---------- Profiluri ----------
            // permisiunea de a publica fără moderare e decizia administratorului, nu a datelor: în datele demo
            // ea stă pentru decizia lui și o are doar coordonatorul cu rangul „Păzitor al pădurii”
            // (coordonator3@greenloot.test); ceilalți doi coordonatori nu o primesc
            db.ProfiluriCoordonator.AddRange(
                ProfilAprobat(coord1, verdeUrban, admin),
                ProfilAprobat(coord2, olteniaCurata, admin),
                ProfilAprobat(coord3, sibiuVerde, admin, poatePublicaDirect: true));
            db.ProfiluriVoluntar.Add(new ProfilVoluntar { UtilizatorId = voluntar.Id });
            await db.SaveChangesAsync();

            // ---------- Acțiuni (datele sunt relative la azi, ca să rămână mereu în viitor) ----------
            db.Actiuni.AddRange(
                CreeazaActiune(coord1, orasId: 1, "Ecologizare în Parcul Tineretului", "ecologizare-parcul-tineretului",
                    zile: 18, ora: 8, minute: 0, durataOre: 4, locuri: 30, lat: 44.405800m, lng: 26.109300m,
                    descriere: "Strângem deșeurile din zona lacului și de pe aleile parcului.",
                    instructiuni: "Ne întâlnim la intrarea dinspre Calea Văcărești.",
                    echipament: "Mănuși și saci (asigurate de organizatori).",
                    tinuta: "Haine comode, încălțăminte închisă.",
                    materiale: [1, 2]),

                CreeazaActiune(coord1, orasId: 2, "Colectare de sticlă în cartierul Nord", "colectare-sticla-ploiesti",
                    zile: 25, ora: 9, minute: 0, durataOre: 4, locuri: 15, lat: 44.957100m, lng: 26.020800m,
                    descriere: "Colectăm sticla din cartier și o predăm la centrul de reciclare.",
                    instructiuni: null, echipament: "Mănuși groase.", tinuta: null,
                    materiale: [3]),

                CreeazaActiune(coord2, orasId: 4, "Curățenie pe malurile Jiului", "malurile-jiului-craiova",
                    zile: 46, ora: 8, minute: 30, durataOre: 5, locuri: 40, lat: 44.383300m, lng: 23.733300m,
                    descriere: "Acțiune de ecologizare pe malurile râului Jiu.",
                    instructiuni: "Punct de întâlnire: podul de la Ișalnița.",
                    echipament: "Cizme de cauciuc recomandate.", tinuta: "Haine de exterior.",
                    materiale: [1, 4, 5]),

                CreeazaActiune(coord3, orasId: 6, "Ecologizare în Pădurea Dumbrava", "padurea-dumbrava-sibiu",
                    zile: 53, ora: 9, minute: 0, durataOre: 5, locuri: 25, lat: 45.760000m, lng: 24.110000m,
                    descriere: "Curățăm traseele din Pădurea Dumbrava.",
                    instructiuni: null, echipament: null, tinuta: "Încălțăminte de drumeție.",
                    materiale: [1, 3]),

                CreeazaActiune(coord3, orasId: 7, "Traseele de pe Tâmpa", "tampa-brasov",
                    zile: 60, ora: 8, minute: 0, durataOre: 4, locuri: 20, lat: 45.636000m, lng: 25.590000m,
                    descriere: "Colectăm deșeurile de pe traseele turistice de pe Tâmpa.",
                    instructiuni: "Ne vedem la baza telecabinei.", echipament: null, tinuta: null,
                    materiale: [5]),

                CreeazaActiune(coord1, orasId: 8, "Curățenie pe plaja din Mamaia", "plaja-mamaia-constanta",
                    zile: 67, ora: 9, minute: 0, durataOre: 3, locuri: 50, lat: 44.250000m, lng: 28.620000m,
                    descriere: "Strângem deșeurile de pe plajă înainte de sezon.",
                    instructiuni: null, echipament: "Saci și mănuși asigurate.", tinuta: null,
                    materiale: [1, 4]),

                // acțiunea E din scenariul 3: propusă de alt coordonator, încă neaprobată (nu apare în lista publică),
                // cu date incomplete: ora și durata nu au fost completate (miezul nopții, o minut)
                CreeazaActiune(coord2, orasId: 5, "Ecologizare pe malul Oltului", "malul-oltului-valcea",
                    zile: 32, ora: 0, minute: 0, durataOre: 0, locuri: 20, lat: 45.099700m, lng: 24.369300m,
                    descriere: "Curățăm malul Oltului în zona Râmnicu Vâlcea.",
                    instructiuni: null, echipament: null, tinuta: null,
                    materiale: [1, 5], status: StatusActiune.PROPUSA, minuteDuratie: 1)
            );
            await db.SaveChangesAsync();

            // coordonatorul cu permisiunea de a publica direct (vezi Profilurile) și-a creat acțiunile aprobate fără
            // moderare: intră în jurnal ca în aplicație, iar lista administratorului cu acțiunile publicate direct
            // are astfel conținut
            var actiuniPublicateDirect = await db.Actiuni
                .Where(a => a.CoordonatorId == coord3.Id && a.Status == StatusActiune.APROBATA)
                .Select(a => a.Id)
                .ToListAsync();
            foreach (var id in actiuniPublicateDirect)
            {
                db.Jurnalizeaza(coord3.Id, OperatiiAudit.PublicareDirectaActiune, EntitatiAudit.Actiune, id,
                    new { rang = RangCoordonator.PAZITOR.ToString(), demo = true });
            }
            await db.SaveChangesAsync();

            await tranzactie.CommitAsync();
        });

        // parola conturilor demo nu se scrie niciodată în jurnal (ajunge în log-urile containerului)
        log.LogInformation("Date demo create: 6 conturi, 3 instituții, 7 acțiuni.");
    }

    // Parola conturilor demo vine din configurare (Demo:Parola), în orice mediu. Fără ea nu se creează niciun cont:
    // o parolă cunoscută (de exemplu cea publicată cândva în README) nu se folosește niciodată. Se cere abia când
    // seeding-ul e pornit, deci o pornire fără date demo nu are nevoie de parolă.
    public static string ParolaConturilorDemo(IServiceProvider services)
    {
        var dinConfigurare = services.GetRequiredService<IConfiguration>()[CheieParola];
        if (string.IsNullOrWhiteSpace(dinConfigurare))
        {
            throw new InvalidOperationException(
                $"Lipsește {CheieParola}: conturile demo nu se creează cu o parolă cunoscută. " +
                "Seteaz-o o singură dată cu " +
                $"dotnet user-secrets set \"{CheieParola}\" \"<o parolă care respectă politica>\" --project server/GreenLoot.Api " +
                $"sau prin variabila de mediu Demo__Parola. " +
                "Politica: cel puțin 8 caractere, cu majusculă, minusculă, cifră și simbol.");
        }

        // parola publicată cândva în README nu se acceptă nici măcar dacă cineva o setează la Demo:Parola
        if (EsteAmprentaParoleiPublicata(dinConfigurare))
        {
            throw new InvalidOperationException(
                $"{CheieParola} este parola demo care a fost publicată în README: conturile demo nu se creează " +
                "cu o parolă cunoscută. Alege alta, care respectă politica.");
        }

        return dinConfigurare;
    }

    // Amprenta SHA-256 (hex, majuscule) a parolei demo din README-ul vechi; valoarea ei nu se scrie în cod,
    // din același motiv ca la cheia JWT (vezi ValidareCheieJwt): se compară doar amprenta. Aceeași parolă e
    // refuzată și la primul administrator configurat (ContInitial)
    internal static bool EsteAmprentaParoleiPublicata(string parola) =>
        string.Equals(
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(parola))),
            "7DBB7F051B44D7D54584A7BC6C32F00DA5A3B5E6973485B9FB176FE56346B3E3",
            StringComparison.Ordinal);

    private static async Task<ApplicationUser> CreeazaContAsync(
        UserManager<ApplicationUser> useri, string email, string prenume, string nume,
        RolUtilizator rol, int orasId, string? parola)
    {
        var cont = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Prenume = prenume,
            Nume = nume,
            Rol = rol,
            OrasId = orasId,
            ConsimtamantLa = DateTime.UtcNow
        };

        var rezultat = parola is null
            ? await useri.CreateAsync(cont)
            : await useri.CreateAsync(cont, parola);

        if (!rezultat.Succeeded)
        {
            // descrierile erorilor Identity nu conțin parola
            var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
            var indicatie = parola is null
                ? ""
                : $" (verifică {CheieParola}: cel puțin 8 caractere, cu majusculă, minusculă, cifră și simbol)";
            throw new InvalidOperationException($"Contul demo {email} nu a putut fi creat: {erori}{indicatie}");
        }

        return cont;
    }

    private static ProfilCoordonator ProfilAprobat(
        ApplicationUser cont, Institutie institutie, ApplicationUser admin, bool poatePublicaDirect = false) => new()
    {
        UtilizatorId = cont.Id,
        InstitutieId = institutie.Id,
        StatusCerere = StatusCerereCoordonator.APROBAT,
        AprobatDeId = admin.Id,
        PoatePublicaDirect = poatePublicaDirect
    };

    // Date pentru Sprint 2. Separat de cele inițiale, ca să apară și în bazele de date deja create.
    public static async Task AdaugaDateSprint2Async(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var useri = services.GetRequiredService<UserManager<ApplicationUser>>();

        if (await db.Users.AnyAsync(u => u.Email == "coordonator.nou@greenloot.test"))
        {
            return;
        }

        var parola = ParolaConturilorDemo(services);

        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await db.Database.BeginTransactionAsync();

            var coord1 = await db.Users.SingleAsync(u => u.Email == "coordonator@greenloot.test");
            var voluntar = await db.Users.SingleAsync(u => u.Email == "voluntar@greenloot.test");
            var institutie = await db.Institutii.OrderBy(i => i.Id).FirstAsync();
            var materiale = await db.Materiale.OrderBy(m => m.Id).Select(m => m.Id).Take(2).ToArrayAsync();

            // cerere de cont de coordonator în așteptare (W10, tab-ul „Cereri coordonator”)
            var coordNou = await CreeazaContAsync(useri, "coordonator.nou@greenloot.test", "Ioana", "Marin",
                RolUtilizator.COORDONATOR, orasId: 1, parola);
            db.ProfiluriCoordonator.Add(new ProfilCoordonator
            {
                UtilizatorId = coordNou.Id,
                InstitutieId = institutie.Id,
                StatusCerere = StatusCerereCoordonator.IN_ASTEPTARE
            });

            // încă doi voluntari, ca validarea să aibă pe cine bifa
            var vol2 = await CreeazaContAsync(useri, "voluntar2@greenloot.test", "Radu", "Georgescu",
                RolUtilizator.VOLUNTAR, orasId: 1, parola);
            var vol3 = await CreeazaContAsync(useri, "voluntar3@greenloot.test", "Maria", "Stoica",
                RolUtilizator.VOLUNTAR, orasId: 1, parola);
            db.ProfiluriVoluntar.AddRange(
                new ProfilVoluntar { UtilizatorId = vol2.Id },
                new ProfilVoluntar { UtilizatorId = vol3.Id });

            // acțiunea A din scenariile de demo 7 și 8: Sibiu, 4 h, încheiată acum 2 zile, de validat (W09).
            // Orașul e altul decât cele din istoricul Anei, ca validarea să acord bonusul „Explorator”.
            var deValidat = CreeazaActiune(coord1, 6, "Curățenie pe malul Cibinului", "curatenie-malul-cibinului",
                zile: -2, ora: 7, minute: 0, durataOre: 4, locuri: 10, lat: 45.7920m, lng: 24.1480m,
                "Strângem deșeurile de pe malul râului Cibin.", null, "Mănuși, saci", null,
                materiale, StatusActiune.DESFASURATA);

            // acțiunea B din scenariul 9: București, 3 h, încheiată ieri. A început după acțiunea A,
            // deci boost-ul primit la validarea lui A se poate folosi aici.
            var deValidatIeri = CreeazaActiune(coord1, 1, "Curățenie pe Valea Cascadelor", "curatenie-valea-cascadelor",
                zile: -1, ora: 8, minute: 0, durataOre: 3, locuri: 8, lat: 44.4310m, lng: 26.0330m,
                "Igienizarea aleilor din cartier.", null, null, null,
                materiale, StatusActiune.DESFASURATA);

            // DESFASURATA de 9 zile, nevalidată: jobul o trece în NEVALIDATA (Cezar)
            var expirata = CreeazaActiune(coord1, 1, "Colectare selectivă în Titan", "colectare-titan",
                zile: -9, ora: 7, minute: 0, durataOre: 3, locuri: 6, lat: 44.4180m, lng: 26.1690m,
                "Sortarea deșeurilor din Parcul IOR.", null, null, null,
                materiale, StatusActiune.DESFASURATA);

            db.Actiuni.AddRange(deValidat, deValidatIeri, expirata);

            foreach (var v in new[] { voluntar, vol2, vol3 })
            {
                db.Inscrieri.Add(new Inscriere
                {
                    ActiuneId = deValidat.Id,
                    VoluntarId = v.Id,
                    InscrisLa = deValidat.Inceput.AddDays(-3)
                });
            }
            // la B: Ana (cu boost-ul din scenariul 7) și voluntar2 (cu boost expirat, excepția din scenariul 9)
            foreach (var v in new[] { voluntar, vol2 })
            {
                db.Inscrieri.Add(new Inscriere
                {
                    ActiuneId = deValidatIeri.Id,
                    VoluntarId = v.Id,
                    InscrisLa = deValidatIeri.Inceput.AddDays(-3)
                });
            }
            db.Inscrieri.Add(new Inscriere
            {
                ActiuneId = expirata.Id,
                VoluntarId = vol3.Id,
                InscrisLa = expirata.Inceput.AddDays(-3)
            });

            await db.SaveChangesAsync();
            await tranzactie.CommitAsync();
        });
    }
    private static Actiune CreeazaActiune(
        ApplicationUser coordonator, int orasId, string titlu, string slugBaza,
        int zile, int ora, int minute, int durataOre, int locuri, decimal lat, decimal lng,
        string descriere, string? instructiuni, string? echipament, string? tinuta,
        int[] materiale, StatusActiune status = StatusActiune.APROBATA, int minuteDuratie = 0)
    {
        // ora este în UTC (în România: +2 iarna)
        var inceput = DateTime.UtcNow.Date.AddDays(zile).AddHours(ora).AddMinutes(minute);

        var actiune = new Actiune
        {
            CoordonatorId = coordonator.Id,
            OrasId = orasId,
            Titlu = titlu,
            Descriere = descriere,
            Instructiuni = instructiuni,
            Echipament = echipament,
            Tinuta = tinuta,
            Lat = lat,
            Lng = lng,
            Inceput = inceput,
            Sfarsit = inceput.AddHours(durataOre).AddMinutes(minuteDuratie),
            NrLocuri = locuri,
            Status = status,
            Slug = $"{slugBaza}-{inceput:ddMM}",
            SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };

        foreach (var materialId in materiale)
        {
            actiune.Materiale.Add(new ActiuneMaterial { MaterialId = materialId });
        }

        return actiune;
    }
}
