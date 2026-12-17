using System.Security.Cryptography;
using GreenLoot.Application.Common;
using GreenLoot.Application.Gamificare;
using GreenLoot.Domain.Audit;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GreenLoot.Infrastructure.Persistence;

// Date demo pentru Review EPIC 1 (16 decembrie): un istoric pe ultimele 90 de zile, ca scorul și rangurile
// coordonatorilor, clasamentul regiunilor, butoaiele de pe hartă și insignele să nu fie goale.
// Toate validările trec prin IGamificareService, ca în aplicație: XP-ul, sticlele și insignele ies din motor.
// Datele sunt relative la ziua în care se creează baza, deci rămân în ferestrele de 30 / 90 de zile.
//
// Ce rezultă (verificat pe formula din 3.5.9):
//   Mihai Ionescu (coordonator@)   o singură acțiune validată în ultimele 90 de zile → Nou (scor neutru 50),
//                                  ca în scenariile 7, 9 și 10; la demo iese din „Nou” după validarea acțiunii A
//   Andrei Stan (coordonator3@)    7 acțiuni validate, câteva absențe, o validare târzie  → Păzitor al pădurii
//   Elena Dumitrescu (coordonator2@) 1 acțiune validată                          → Nou (scor neutru 50)
//   Ana (voluntar@): 202 XP, nivelul 2, 20 de sticle, insigna „Primul pas”, niciun boost (DateDemoGamificare);
//     boost-ul îl primește abia la validarea acțiunii A, în scenariul 7.
//   Radu (voluntar2@): un boost expirat, primit acum peste 30 de zile (excepția din scenariul 9).
//   Acțiunile C (locuri epuizate) și D (suprapunere) din scenariul 4, vezi mai jos.
//   Butoaiele: obiectivele regiunilor sunt alese din kg validate, ca procentele să fie
//     Sudul Transilvaniei ~78%, Muntenia ~64%, Oltenia ~41%, Dobrogea ~27% (Figura 4b).
public static class DateDemoSprint3
{
    private const string Prefix = "demo-s3-";

    public static async Task InitializeazaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var useri = services.GetRequiredService<UserManager<ApplicationUser>>();
        var gamificare = services.GetRequiredService<IGamificareService>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DateDemoSprint3));

        if (await db.Actiuni.AnyAsync(a => a.Slug.StartsWith(Prefix)))
        {
            return;
        }

        var mihai = await db.Users.SingleOrDefaultAsync(u => u.Email == "coordonator@greenloot.test");
        var elena = await db.Users.SingleOrDefaultAsync(u => u.Email == "coordonator2@greenloot.test");
        var andrei = await db.Users.SingleOrDefaultAsync(u => u.Email == "coordonator3@greenloot.test");
        var radu = await db.Users.SingleOrDefaultAsync(u => u.Email == "voluntar2@greenloot.test");
        var maria = await db.Users.SingleOrDefaultAsync(u => u.Email == "voluntar3@greenloot.test");
        if (mihai is null || elena is null || andrei is null || radu is null || maria is null)
        {
            return;
        }

        var parola = DateDemo.ParolaConturilorDemo(services);

        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            await using var tranzactie = await db.Database.BeginTransactionAsync();

            // ---------- voluntari noi, din mai multe orașe ----------
            var vlad = await VoluntarAsync(db, useri, parola, "voluntar4@greenloot.test", "Vlad", "Neagu", orasId: 1);
            var irina = await VoluntarAsync(db, useri, parola, "voluntar5@greenloot.test", "Irina", "Tudor", orasId: 2);
            var paul = await VoluntarAsync(db, useri, parola, "voluntar6@greenloot.test", "Paul", "Matei", orasId: 7);
            var sorina = await VoluntarAsync(db, useri, parola, "voluntar7@greenloot.test", "Sorina", "Lupu", orasId: 8);
            var dan = await VoluntarAsync(db, useri, parola, "voluntar8@greenloot.test", "Dan", "Iliescu", orasId: 6);
            var bianca = await VoluntarAsync(db, useri, parola, "voluntar9@greenloot.test", "Bianca", "Rusu", orasId: 4);
            await db.SaveChangesAsync();

            var v = new Validator(db, gamificare);

            // ---------- Mihai: o singură acțiune validată, la peste 30 de zile (deci rangul „Nou”) ----------
            // Radu primește aici recunoașterea al cărei boost e expirat la demo (vezi mai jos).
            var m1 = await v.ActiuneAsync(mihai.Id, 1, "Curățenie în Parcul Moghioroș", "moghioros",
                zile: -62, ore: 3, 44.4510m, 26.1530m, [1],
                [(radu.Id, true), (maria.Id, true), (vlad.Id, true), (irina.Id, true)],
                [(1, 30m)], zileValidare: 1);

            // ---------- Andrei: Muntenia și Dobrogea, validări prompte, prezență mare ----------
            var m2 = await v.ActiuneAsync(andrei.Id, 2, "Colectare PET în Parcul Tineretului Ploiești", "pet-ploiesti",
                zile: -18, ore: 4, 44.9300m, 26.0390m, [1],
                [(radu.Id, true), (vlad.Id, true), (irina.Id, true), (paul.Id, true), (sorina.Id, false)],
                [(1, 48m)], zileValidare: 1);

            var m3 = await v.ActiuneAsync(andrei.Id, 3, "Ecologizare pe malul Argeșului", "malul-argesului",
                zile: -12, ore: 4, 44.8420m, 24.8810m, [1, 4],
                [(radu.Id, true), (maria.Id, true), (vlad.Id, true), (paul.Id, true)],
                [(1, 70m), (4, 20m)], zileValidare: 1);

            // fără Ana: ea are doar cele două participări din istoric (DateDemoGamificare)
            var m4 = await v.ActiuneAsync(andrei.Id, 1, "Ecologizare în Parcul Titan", "parcul-titan",
                zile: -10, ore: 2, 44.4220m, 26.1700m, [1, 2],
                [(maria.Id, true), (irina.Id, true)],
                [(1, 9m), (2, 3m)], zileValidare: 1);

            var m5 = await v.ActiuneAsync(andrei.Id, 8, "Curățenie pe plaja Modern", "plaja-modern",
                zile: -6, ore: 3, 44.1770m, 28.6560m, [1, 4],
                [(vlad.Id, true), (irina.Id, true), (sorina.Id, true)],
                [(1, 22m), (4, 8m)], zileValidare: 1);

            // ---------- Andrei: Sudul Transilvaniei, câteva absențe, o validare târzie ----------
            var a1 = await v.ActiuneAsync(andrei.Id, 7, "Curățenie în Pădurea Răcădău", "padurea-racadau",
                zile: -20, ore: 4, 45.6260m, 25.6110m, [1, 5],
                [(paul.Id, true), (sorina.Id, true), (dan.Id, true), (bianca.Id, false)],
                [(1, 25m), (5, 15m)], zileValidare: 3);

            var a2 = await v.ActiuneAsync(andrei.Id, 6, "Ecologizare în Parcul Sub Arini", "parcul-sub-arini",
                zile: -9, ore: 3, 45.7840m, 24.1460m, [1],
                [(paul.Id, true), (dan.Id, true), (bianca.Id, false)],
                [(1, 25m)], zileValidare: 8);

            // ---------- Elena: Oltenia, o singură acțiune validată (rang Nou) ----------
            await v.ActiuneAsync(elena.Id, 4, "Curățenie în Parcul Romanescu", "parcul-romanescu",
                zile: -15, ore: 3, 44.3020m, 23.8000m, [1, 3],
                [(sorina.Id, true), (bianca.Id, true)],
                [(1, 10m), (3, 8m)], zileValidare: 2);

            // ---------- recunoașteri (CF-C12): cel mult 3 pe acțiune, doar pentru VALIDAT ----------
            var p = await Parametri.IncarcaAsync(db);
            // boost-ul lui Radu e primit la o acțiune validată acum peste 30 de zile, deci la demo e expirat
            await v.RecunoastereAsync(m1, radu.Id, (short)p.BoostProcent, p.BoostZile, "Cel mai harnic de pe mal.");
            await v.RecunoastereAsync(m4, irina.Id, (short)p.BoostProcent, p.BoostZile, null);
            await db.SaveChangesAsync();

            // ---------- feedback (CF-V21): doar în 14 zile de la validare ----------
            await v.FeedbackAsync(m3, radu.Id, 5, "Foarte bine organizat, saci și mănuși pentru toți.");
            await v.FeedbackAsync(m3, maria.Id, 5, null);
            await v.FeedbackAsync(m3, vlad.Id, 4, "Am terminat puțin mai târziu decât era anunțat.");
            await v.FeedbackAsync(m3, paul.Id, 5, null);
            await v.FeedbackAsync(m4, maria.Id, 5, "Grupul a fost super!");
            await v.FeedbackAsync(m4, irina.Id, 5, null);
            await v.FeedbackAsync(m5, vlad.Id, 5, null);
            await v.FeedbackAsync(m5, irina.Id, 5, "Plaja arăta complet altfel la final.");
            await v.FeedbackAsync(m5, sorina.Id, 5, null);
            await v.FeedbackAsync(a2, paul.Id, 4, null);
            await v.FeedbackAsync(a2, dan.Id, 3, "Instrucțiunile de întâlnire au fost neclare.");
            await db.SaveChangesAsync();

            // insignele care depind de recunoașteri (Apreciat) se evaluează după ce acestea sunt salvate
            foreach (var id in new[] { radu.Id, irina.Id })
            {
                await gamificare.EvalueazaInsigneAsync(id);
            }
            await db.SaveChangesAsync();

            // ---------- acțiunile C și D din scenariul 4 (excepțiile „locuri epuizate” și „suprapunere”) ----------
            // Amândouă sunt în București, în aceeași zi și la aceleași ore cu „Ecologizare în Parcul Tineretului”
            // (DateDemo), acțiunea la care voluntarul se înscrie în scenariul 4: la C nu mai sunt locuri libere,
            // iar la D înscrierea e refuzată pentru că voluntarul are deja o înscriere în același interval.
            var acum = DateTime.UtcNow;
            var inceputCd = acum.Date.AddDays(18).AddHours(8);
            var c = ActiuneViitoare(elena.Id, 1, "Ecologizare în Parcul Cișmigiu", "parcul-cismigiu",
                inceputCd, ore: 4, locuri: 3, 44.4320m, 26.0900m, [1]);
            var d = ActiuneViitoare(andrei.Id, 1, "Curățenie pe lacul Floreasca", "lacul-floreasca",
                inceputCd, ore: 4, locuri: 20, 44.4520m, 26.0880m, [1, 2]);
            db.Actiuni.AddRange(c, d);
            foreach (var voluntar in new[] { vlad, irina, paul })
            {
                db.Inscrieri.Add(new Inscriere
                {
                    ActiuneId = c.Id,
                    VoluntarId = voluntar.Id,
                    InscrisLa = acum.AddDays(-2)
                });
            }

            // și acțiunea D e a coordonatorului care poate publica direct (DateDemo): în jurnal e publicată direct de el
            db.Jurnalizeaza(andrei.Id, OperatiiAudit.PublicareDirectaActiune, EntitatiAudit.Actiune, d.Id,
                new { rang = RangCoordonator.PAZITOR.ToString(), demo = true });
            await db.SaveChangesAsync();

            // ---------- obiectivele regiunilor, pentru butoaie (procentele din Figura 4b) ----------
            await ObiectiveRegiuniAsync(db, new Dictionary<int, decimal>
            {
                [1] = 0.64m, // Muntenia
                [2] = 0.41m, // Oltenia
                [3] = 0.78m, // Sudul Transilvaniei
                [4] = 0.27m  // Dobrogea
            });

            await tranzactie.CommitAsync();
        });

        log.LogInformation("Date demo Sprint 3 create: 6 voluntari, 8 acțiuni validate, 2 acțiuni viitoare (C și D), " +
                           "recunoașteri, feedback, obiectivele regiunilor.");
    }

    private static async Task<ApplicationUser> VoluntarAsync(GreenLootDbContext db, UserManager<ApplicationUser> useri,
        string parola, string email, string prenume, string nume, int orasId)
    {
        var cont = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            Prenume = prenume,
            Nume = nume,
            Rol = RolUtilizator.VOLUNTAR,
            OrasId = orasId,
            ConsimtamantLa = DateTime.UtcNow
        };
        var rezultat = await useri.CreateAsync(cont, parola);
        if (!rezultat.Succeeded)
        {
            // descrierile erorilor Identity nu conțin parola
            var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
            throw new InvalidOperationException(
                $"Contul demo {email} nu a putut fi creat: {erori} " +
                $"(verifică {DateDemo.CheieParola}: cel puțin 8 caractere, cu majusculă, minusculă, cifră și simbol)");
        }

        db.ProfiluriVoluntar.Add(new ProfilVoluntar { UtilizatorId = cont.Id });
        return cont;
    }

    // o acțiune viitoare, aprobată. Slug-ul are prefixul datelor din Sprint 3, deci intră și sub marcatorul
    // de idempotență al pasului (vezi InitializeazaAsync).
    private static Actiune ActiuneViitoare(Guid coordonatorId, int orasId, string titlu, string slug,
        DateTime inceput, int ore, int locuri, decimal lat, decimal lng, int[] materiale)
    {
        var actiune = new Actiune
        {
            CoordonatorId = coordonatorId,
            OrasId = orasId,
            Titlu = titlu,
            Descriere = "Acțiune demonstrativă aprobată (scenariul 4 din Review EPIC 1).",
            Lat = lat,
            Lng = lng,
            Inceput = inceput,
            Sfarsit = inceput.AddHours(ore),
            NrLocuri = locuri,
            Status = StatusActiune.APROBATA,
            Slug = $"{Prefix}{slug}-{inceput:ddMM}",
            SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32))
        };
        foreach (var m in materiale)
        {
            actiune.Materiale.Add(new ActiuneMaterial { MaterialId = m });
        }
        return actiune;
    }

    // obiectiv = kg validate în ultimele 12 luni / procentul dorit, rotunjit în sus la 5 kg;
    // doar pentru regiunile care nu au încă un obiectiv
    private static async Task ObiectiveRegiuniAsync(GreenLootDbContext db, Dictionary<int, decimal> procente)
    {
        var deLa = DateTime.UtcNow.AddMonths(-12);
        var kg = await db.Cantitati
            .Where(c => c.Actiune.Status == StatusActiune.VALIDATA && c.Actiune.Inceput >= deLa)
            .GroupBy(c => c.Actiune.Oras.RegiuneId)
            .Select(g => new { RegiuneId = g.Key, Kg = g.Sum(c => c.Kg) })
            .ToDictionaryAsync(x => x.RegiuneId, x => x.Kg);

        var regiuni = await db.Regiuni.Where(r => r.ObiectivKgAnual == null).ToListAsync();
        foreach (var r in regiuni)
        {
            if (!procente.TryGetValue(r.Id, out var procent) || !kg.TryGetValue(r.Id, out var total) || total <= 0)
            {
                continue;
            }
            r.ObiectivKgAnual = (int)(Math.Ceiling(total / procent / 5m) * 5m);
        }
        await db.SaveChangesAsync();
    }

    // aceiași pași ca validarea din W09: înscrieri decise → SaveChanges → puncte → acțiunea VALIDATA → SaveChanges
    private sealed class Validator(GreenLootDbContext db, IGamificareService gamificare)
    {
        public sealed record Rezultat(Actiune Actiune, Dictionary<Guid, Inscriere> Inscrieri);

        public async Task<Rezultat> ActiuneAsync(Guid coordonatorId, int orasId, string titlu, string slug,
            int zile, int ore, decimal lat, decimal lng, int[] materiale,
            (Guid Voluntar, bool Prezent)[] participanti, (int Material, decimal Kg)[] cantitati, int zileValidare)
        {
            var inceput = DateTime.UtcNow.Date.AddDays(zile).AddHours(7);
            var actiune = new Actiune
            {
                CoordonatorId = coordonatorId,
                OrasId = orasId,
                Titlu = titlu,
                Descriere = "Acțiune demonstrativă, deja validată (istoricul pentru Review EPIC 1).",
                Lat = lat,
                Lng = lng,
                Inceput = inceput,
                Sfarsit = inceput.AddHours(ore),
                NrLocuri = Math.Max(10, participanti.Length * 2),
                Status = StatusActiune.DESFASURATA,
                Slug = $"{Prefix}{slug}-{inceput:ddMM}",
                SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                CreataLa = inceput.AddDays(-14)
            };
            foreach (var m in materiale)
            {
                actiune.Materiale.Add(new ActiuneMaterial { MaterialId = m });
            }
            db.Actiuni.Add(actiune);

            var inscrieri = new Dictionary<Guid, Inscriere>();
            foreach (var (voluntar, _) in participanti)
            {
                var i = new Inscriere { ActiuneId = actiune.Id, VoluntarId = voluntar, InscrisLa = inceput.AddDays(-5) };
                inscrieri[voluntar] = i;
                db.Inscrieri.Add(i);
            }
            foreach (var (material, kg) in cantitati)
            {
                db.Cantitati.Add(new Cantitate { ActiuneId = actiune.Id, MaterialId = material, Kg = kg });
            }
            await db.SaveChangesAsync();

            foreach (var (voluntar, prezent) in participanti)
            {
                var i = inscrieri[voluntar];
                i.Status = prezent ? StatusInscriere.VALIDAT : StatusInscriere.ABSENT;
                i.OreValidate = prezent ? ore : null;
            }
            await db.SaveChangesAsync();

            var inainteDeValidare = DateTime.UtcNow.AddSeconds(-1);
            await gamificare.AplicaValidareAsync(actiune.Id);

            actiune.Status = StatusActiune.VALIDATA;
            actiune.ValidataLa = actiune.Sfarsit.AddDays(zileValidare);
            await db.SaveChangesAsync();

            // la fel ca la celelalte date demo: notificările validării primesc data validării și sunt citite
            var voluntari = participanti.Select(p => p.Voluntar).ToArray();
            await db.Notificari
                .Where(n => EF.Constant(voluntari).Contains(n.UtilizatorId) && n.CreataLa >= inainteDeValidare)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(n => n.CreataLa, actiune.ValidataLa!.Value)
                    .SetProperty(n => n.Citita, true));

            return new Rezultat(actiune, inscrieri);
        }

        public Task RecunoastereAsync(Rezultat r, Guid voluntarId, short procent, int zile, string? mesaj)
        {
            var acordata = r.Actiune.ValidataLa!.Value;
            db.Recunoasteri.Add(new Recunoastere
            {
                InscriereId = r.Inscrieri[voluntarId].Id,
                VoluntarId = voluntarId,
                Procent = procent,
                Mesaj = mesaj,
                AcordataLa = acordata,
                ExpiraLa = acordata.AddDays(zile)
            });
            // notificarea se adaugă direct, cu data acordării (în trecut), nu prin INotificariService.Adauga
            db.Notificari.Add(new Notificare
            {
                UtilizatorId = voluntarId,
                Tip = TipuriNotificare.RecunoasterePrimita,
                Mesaj = $"Ai primit o recunoaștere la „{r.Actiune.Titlu}”: +{procent}% XP la următoarea participare validată.",
                Link = "/containerul-meu",
                CreataLa = acordata
            });
            return Task.CompletedTask;
        }

        public async Task FeedbackAsync(Rezultat r, Guid voluntarId, short nota, string? comentariu)
        {
            var inscriere = r.Inscrieri[voluntarId];
            db.Feedbackuri.Add(new Feedback
            {
                InscriereId = inscriere.Id,
                Nota = nota,
                Comentariu = comentariu,
                CreatLa = DateTime.UtcNow
            });
            await gamificare.AplicaFeedbackAsync(inscriere.Id);
        }
    }
}
