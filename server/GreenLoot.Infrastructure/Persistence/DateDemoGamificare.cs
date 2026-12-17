using System.Security.Cryptography;
using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Infrastructure.Persistence;

// Date demo pentru gamificare: Ana (voluntar@greenloot.test) are două participări validate, în București
// și în Brașov, ultima din luna trecută, ca să aibă XP, nivel și sticle în container, dar niciun boost
// (îl primește abia la demo). Cifrele sunt cele din scenariile 8 și 9 (202 XP; apoi 91 XP la Sibiu și 60 XP
// în București), fără feedback:
//   luna de acum 4 luni: 4 h în București, 12 kg → 60 + Primul pas 30 + Impact 10 = 100 XP (10 sticle)
//   luna trecută: 5,7 h validate dintr-o acțiune de 6 h, în Brașov, 8 kg, seria 1
//                  → 70 + Explorator 15 + Impact 10 = 102 XP (10 sticle)
//   total 202 XP → nivelul 2 (Răsad), 20 de sticle
// Lunile nu sunt consecutive, deci la validarea din Sibiu (scenariul 7) seria este 2 (luna trecută și luna
// curentă), multiplicatorul 1,1, iar Sibiul e al treilea oraș: se acordă și insigna „Explorator”.
// Prima participare e cu peste 90 de zile în urmă: Mihai rămâne cu o singură acțiune validată în ultimele
// 90 de zile (rangul „Nou” și scorul neutru 50, ca în scenariu).
// Validarea trece prin același IGamificareService ca în aplicație, deci verifică și calculul.
public static class DateDemoGamificare
{
    private const string SlugLuna1 = "ecologizare-parcul-carol";

    public static async Task InitializeazaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var gamificare = services.GetRequiredService<IGamificareService>();

        if (await db.Actiuni.AnyAsync(a => a.Slug.StartsWith(SlugLuna1)))
        {
            return;
        }

        var ana = await db.Users.SingleOrDefaultAsync(u => u.Email == "voluntar@greenloot.test");
        var coordBucuresti = await db.Users.SingleOrDefaultAsync(u => u.Email == "coordonator@greenloot.test");
        var coordSibiu = await db.Users.SingleOrDefaultAsync(u => u.Email == "coordonator3@greenloot.test");
        if (ana is null || coordBucuresti is null || coordSibiu is null)
        {
            return;
        }

        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await db.Database.BeginTransactionAsync();

            var material = await db.Materiale.OrderBy(m => m.Id).Select(m => m.Id).FirstAsync();

            // ziua 10 din luna trecută și din luna de acum 4 luni (nu sunt consecutive): a doua participare are
            // seria 1, iar cea de la demo, din luna curentă, seria 2. Se raportează la luna acțiunii A
            // (acum 2 zile, vezi DateDemo.AdaugaDateSprint2Async), ca seria să iasă la fel și când baza se
            // creează în primele zile ale lunii.
            var lunaActiuniiA = DateTime.UtcNow.Date.AddDays(-2);
            var luna2 = new DateTime(lunaActiuniiA.Year, lunaActiuniiA.Month, 10, 7, 0, 0, DateTimeKind.Utc).AddMonths(-1);
            var luna1 = luna2.AddMonths(-3);

            var a1 = Actiune(coordBucuresti.Id, coordBucuresti.OrasId, "Ecologizare în Parcul Carol", SlugLuna1,
                luna1, ore: 4, 44.4140m, 26.0960m, material);
            var a2 = Actiune(coordSibiu.Id, orasId: 7, "Ecologizare în Parcul Titulescu", "ecologizare-parcul-titulescu",
                luna2, ore: 6, 45.6560m, 25.6010m, material);
            db.Actiuni.AddRange(a1, a2);

            var i1 = new Inscriere { ActiuneId = a1.Id, VoluntarId = ana.Id, InscrisLa = a1.Inceput.AddDays(-5) };
            var i2 = new Inscriere { ActiuneId = a2.Id, VoluntarId = ana.Id, InscrisLa = a2.Inceput.AddDays(-5) };
            db.Inscrieri.AddRange(i1, i2);

            db.Cantitati.AddRange(
                new Cantitate { ActiuneId = a1.Id, MaterialId = material, Kg = 12m },
                new Cantitate { ActiuneId = a2.Id, MaterialId = material, Kg = 8m });

            await db.SaveChangesAsync();

            // în ordinea cronologică, ca seria și „Primul pas” să iasă ca în raport
            await ValideazaAsync(db, gamificare, a1, i1, ore: 4m);
            await ValideazaAsync(db, gamificare, a2, i2, ore: 5.7m);

            await tranzactie.CommitAsync();
        });
    }

    // Insignele se acordă la validare (din Sprint 3). Participările validate înainte de Sprint 3
    // (datele demo de mai sus, testele echipei) nu le-au primit: aici se acordă retroactiv.
    // Rulează la fiecare pornire în Development; o insignă deja obținută nu se acordă din nou.
    public static async Task CompleteazaInsigneAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var gamificare = services.GetRequiredService<IGamificareService>();

        var voluntari = await db.Inscrieri
            .Where(i => i.Status == StatusInscriere.VALIDAT)
            .Select(i => i.VoluntarId)
            .Distinct()
            .ToListAsync();

        foreach (var voluntarId in voluntari)
        {
            await gamificare.EvalueazaInsigneAsync(voluntarId);
        }

        await db.SaveChangesAsync();
    }

    // aceiași pași ca validarea din W09: înscrieri → SaveChanges → puncte → acțiunea VALIDATA → SaveChanges
    private static async Task ValideazaAsync(GreenLootDbContext db, IGamificareService gamificare,
        Actiune actiune, Inscriere inscriere, decimal ore)
    {
        inscriere.Status = StatusInscriere.VALIDAT;
        inscriere.OreValidate = ore;
        await db.SaveChangesAsync();

        var inainteDeValidare = DateTime.UtcNow.AddSeconds(-1);
        await gamificare.AplicaValidareAsync(actiune.Id);

        actiune.Status = StatusActiune.VALIDATA;
        actiune.ValidataLa = actiune.Sfarsit.AddDays(1);
        await db.SaveChangesAsync();

        // notificările pe care le-a scris validarea (participare validată, insignă) sunt despre o acțiune din
        // urmă cu mai multe luni: primesc data validării și sunt citite, ca bellul unui cont demo să nu se
        // deschidă cu vești necitite despre acțiuni vechi
        await db.Notificari
            .Where(n => n.UtilizatorId == inscriere.VoluntarId && n.CreataLa >= inainteDeValidare)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.CreataLa, actiune.ValidataLa!.Value)
                .SetProperty(n => n.Citita, true));
    }

    private static Actiune Actiune(Guid coordonatorId, int orasId, string titlu, string slugBaza,
        DateTime inceput, int ore, decimal lat, decimal lng, int materialId)
    {
        var actiune = new Actiune
        {
            CoordonatorId = coordonatorId,
            OrasId = orasId,
            Titlu = titlu,
            Descriere = "Acțiune demonstrativă, deja validată, pentru containerul SGR.",
            Lat = lat,
            Lng = lng,
            Inceput = inceput,
            Sfarsit = inceput.AddHours(ore),
            NrLocuri = 15,
            Status = StatusActiune.DESFASURATA,
            Slug = $"{slugBaza}-{inceput:ddMM}",
            SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };
        actiune.Materiale.Add(new ActiuneMaterial { MaterialId = materialId });
        return actiune;
    }
}
