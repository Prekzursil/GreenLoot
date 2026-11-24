using System.Security.Cryptography;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Persistence;

// Date demonstrative pentru development (D1): conturi pentru fiecare rol, instituții și acțiuni.
// Rulează la pornirea API-ului, doar în Development, și doar dacă baza de date nu are încă un ADMIN.
// Toate conturile demo (în afară de SISTEM) au parola ParolaDemo.
public static class DateDemo
{
    public const string ParolaDemo = "Demo1234!";

    public static async Task InitializeazaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var useri = services.GetRequiredService<UserManager<ApplicationUser>>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DateDemo));

        if (await db.Users.AnyAsync(u => u.Rol == RolUtilizator.ADMIN))
        {
            return;
        }

        // cu EnableRetryOnFailure, o tranzacție proprie trebuie rulată prin strategia de reîncercare
        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await db.Database.BeginTransactionAsync();

            // ---------- Conturi ----------
            var admin = await CreeazaContAsync(useri, "admin@greenloot.test", "Admin", "GreenLoot",
                RolUtilizator.ADMIN, orasId: 1, ParolaDemo);

            // contul tehnic pentru operațiile automate (jurnal, joburi); nu are parolă, deci nu se poate autentifica
            await CreeazaContAsync(useri, "sistem@greenloot.test", "Sistem", "GreenLoot",
                RolUtilizator.SISTEM, orasId: 1, parola: null);

            var coord1 = await CreeazaContAsync(useri, "coordonator@greenloot.test", "Mihai", "Ionescu",
                RolUtilizator.COORDONATOR, orasId: 1, ParolaDemo);
            var coord2 = await CreeazaContAsync(useri, "coordonator2@greenloot.test", "Elena", "Dumitrescu",
                RolUtilizator.COORDONATOR, orasId: 4, ParolaDemo);
            var coord3 = await CreeazaContAsync(useri, "coordonator3@greenloot.test", "Andrei", "Stan",
                RolUtilizator.COORDONATOR, orasId: 6, ParolaDemo);

            var voluntar = await CreeazaContAsync(useri, "voluntar@greenloot.test", "Ana", "Popescu",
                RolUtilizator.VOLUNTAR, orasId: 1, ParolaDemo);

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
            db.ProfiluriCoordonator.AddRange(
                ProfilAprobat(coord1, verdeUrban, admin),
                ProfilAprobat(coord2, olteniaCurata, admin),
                ProfilAprobat(coord3, sibiuVerde, admin));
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

                // propusă, încă neaprobată: pentru moderarea din Sprint 2 (nu apare în lista publică)
                CreeazaActiune(coord2, orasId: 5, "Ecologizare pe malul Oltului", "malul-oltului-valcea",
                    zile: 32, ora: 9, minute: 0, durataOre: 4, locuri: 20, lat: 45.099700m, lng: 24.369300m,
                    descriere: "Curățăm malul Oltului în zona Râmnicu Vâlcea.",
                    instructiuni: null, echipament: null, tinuta: null,
                    materiale: [1, 5], status: StatusActiune.PROPUSA)
            );
            await db.SaveChangesAsync();

            await tranzactie.CommitAsync();
        });

        log.LogInformation("Date demo create: 6 conturi, 3 instituții, 7 acțiuni. Parola conturilor demo: {Parola}", ParolaDemo);
    }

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
            var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Contul demo {email} nu a putut fi creat: {erori}");
        }

        return cont;
    }

    private static ProfilCoordonator ProfilAprobat(ApplicationUser cont, Institutie institutie, ApplicationUser admin) => new()
    {
        UtilizatorId = cont.Id,
        InstitutieId = institutie.Id,
        StatusCerere = StatusCerereCoordonator.APROBAT,
        AprobatDeId = admin.Id
    };

    private static Actiune CreeazaActiune(
        ApplicationUser coordonator, int orasId, string titlu, string slugBaza,
        int zile, int ora, int minute, int durataOre, int locuri, decimal lat, decimal lng,
        string descriere, string? instructiuni, string? echipament, string? tinuta,
        int[] materiale, StatusActiune status = StatusActiune.APROBATA)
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
            Sfarsit = inceput.AddHours(durataOre),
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
