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

// Datele demonstrative pentru Review EPIC 1 (16 decembrie), potrivite cu documentul „Scenariile demonstrației”.
// Rulează la pornirea API-ului, doar în Development și doar pe o bază goală (fără niciun ADMIN).
// Toate conturile demo, în afară de SISTEM, au parola ParolaDemo.
//
// Istoricul se construiește ca în aplicație, eveniment cu eveniment, în ordine cronologică:
// conturi → cereri de coordonator aprobate → acțiuni propuse → aprobate → înscrieri și retrageri →
// reamintiri → încheiere (job) → validare (aceiași pași ca W09, cu IGamificareService) → evaluări.
// Fiecare eveniment primește data lui (tranzacții, notificări, insigne, jurnal), așa că seria lunară,
// „Primul pas”, boost-urile, liga lunii, clasamentul regiunilor și scorurile coordonatorilor ies din aceleași
// reguli ca în aplicație. Triggerele și CHECK-urile din baza de date verifică toate inserările.
//
// Starea la începutul demonstrației (verificată prin simulare):
//   Ana (voluntar@)        202 XP și 20 de sticle, nivelul Răsad, București; participări validate în august
//                          (1 h, Primul pas: 60 XP), pe 19 septembrie (Ziua Curățeniei, 5,5 h: 82 XP)
//                          și în noiembrie la Brașov (2,5 h, Explorator: 60 XP); fără boost.
//   Mihai (coordonator@)   o singură acțiune validată în ultimele 90 de zile → rangul „Nou”, scorul 50.
//   A (Sibiu, încheiată acum 2 zile): Ana, Radu (voluntar2), Maria (voluntar3)      → scenariile 7 și 8
//   B (București, încheiată ieri): Ana, Radu (cu un boost expirat)                  → scenariul 9
//   C (plină), D (se suprapune cu acțiunea la care e înscrisă Ana), E (propusă, incompletă)
//   După validarea lui A: Ana 293 XP (+91: 66 + 15 Explorator + 10 Impact), 9 sticle, insigna Explorator;
//   Mihai iese din „Nou”. După B: Ana 353 XP (+60: 55 + 5 boost), nivelul Puiet.
//   Sticle (Frunze): 20 → 29/30 după A → 35 după B: containerul (30 în demo) se golește, rămân 5.
//   Ranguri: Andrei Păzitor, Sorin și Cristina Silvicultor, Gabriela Grădinar, ceilalți Nou.
public static partial class DateDemo
{
    public const string ParolaDemo = "Demo1234!";

    public static async Task InitializeazaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<GreenLootDbContext>();
        var useri = services.GetRequiredService<UserManager<ApplicationUser>>();
        var gamificare = services.GetRequiredService<IGamificareService>();
        var log = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DateDemo));

        if (await db.Users.AnyAsync(u => u.Rol == RolUtilizator.ADMIN))
        {
            return;
        }

        // cu EnableRetryOnFailure, o tranzacție proprie trebuie rulată prin strategia de reîncercare;
        // la o reîncercare totul pornește de la zero
        var strategie = db.Database.CreateExecutionStrategy();
        await strategie.ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tranzactie = await db.Database.BeginTransactionAsync();
            await new Semanator(db, useri, gamificare, DateTime.UtcNow).RuleazaAsync();
            await tranzactie.CommitAsync();
        });

        log.LogInformation("Date demo create: {Coordonatori} coordonatori, {Voluntari} voluntari, {Actiuni} acțiuni.",
            Coordonatori.Length, Voluntari.Length, Actiuni.Length);
    }

    // ---------- forma datelor (valorile sunt în DateDemo.Date.cs) ----------

    private enum TipActiune { Trecuta, Incheiata, Viitoare, Alta }

    private sealed record Inst(string K, string Denumire, string Cui, bool Acreditata, string Email);

    private sealed record Coord(string K, string Email, string Prenume, string Nume, int Oras, string Inst,
        StatusCerereCoordonator Status, int ZileCont);

    private sealed record Vol(string K, string Email, string Prenume, string Nume, int Oras, int ZileCont);

    // Decizie: P = prezent (cu Ore), A = absent, R = retras cu mai mult de 24 h înainte,
    // T = retras în ultimele 24 h, I = înscris (acțiune nevalidată încă sau viitoare)
    private sealed record Part(string Vol, decimal? Ore, char Decizie);

    // Cand: „zc±N” = față de Ziua Curățeniei (a treia sâmbătă din septembrie), „now±N” = față de azi.
    // Pentru Trecuta e ziua începutului, pentru Incheiata ziua sfârșitului; Ora e ora de început, în UTC.
    private sealed record Act(string K, TipActiune Tip, string Coord, int Oras, string Titlu, string Slug,
        decimal Lat, decimal Lng, int[] Materiale, int Locuri,
        string Descriere, string? Echipament, string? Tinuta, string? Instructiuni,
        string Cand, int Ora, int Ore, Part[] Participanti,
        (int Material, decimal Kg)[]? Kg = null, double ZileValidare = 1, bool DeAdmin = false,
        (string Vol, string? Mesaj)[]? Recunoasteri = null,
        (string Vol, short Nota, string? Comentariu)[]? Feedback = null,
        StatusActiune Status = StatusActiune.VALIDATA, string? Motiv = null, MotivAnulare? MotivAnulare = null);

    private sealed class Semanator(
        GreenLootDbContext db,
        UserManager<ApplicationUser> useri,
        IGamificareService gamificare,
        DateTime acum)
    {
        private DateTime? _ziuaCurateniei;
        private readonly Dictionary<string, Guid> _conturi = new();
        private readonly Dictionary<string, int> _institutii = new();
        private readonly Dictionary<string, Actiune> _actiuni = new();
        private readonly Dictionary<(string Actiune, string Vol), Inscriere> _inscrieri = new();
        private readonly List<(DateTime La, int Ordine, bool Necitit, Func<Task> Fa)> _evenimente = new();
        private Guid _admin;
        private Guid _sistem;
        private Parametri _p = null!;

        public async Task RuleazaAsync()
        {
            _p = await Parametri.IncarcaAsync(db);

            // ---------- momentele fiecărei acțiuni și ale fiecărei înscrieri ----------
            var momente = Actiuni.ToDictionary(a => a.K, Momente);
            var inscrieri = Actiuni
                .SelectMany(a => a.Participanti.Select((p, j) => (Act: a, Part: p, La: MomentInscriere(momente[a.K], j, a.Participanti.Length))))
                .ToList();

            // un cont există înainte de prima lui folosire (acțiune creată, înscriere)
            DateTime CreareCoordonator(Coord c)
            {
                var prima = Actiuni.Where(a => a.Coord == c.K).Select(a => momente[a.K].Creata).DefaultIfEmpty(acum).Min();
                return Min(acum.AddDays(-c.ZileCont), prima.AddDays(-3));
            }
            DateTime CreareVoluntar(Vol v)
            {
                var prima = inscrieri.Where(i => i.Part.Vol == v.K).Select(i => i.La).DefaultIfEmpty(acum).Min();
                return Min(acum.AddDays(-v.ZileCont), prima.AddDays(-2));
            }

            // ---------- conturile de bază și instituțiile ----------
            var inceput = acum.AddDays(-250);
            _admin = (await ContAsync("admin@greenloot.test", "Admin", "GreenLoot", RolUtilizator.ADMIN, 1, inceput, ParolaDemo)).Id;
            // contul tehnic pentru operațiile automate (jurnal, joburi); fără parolă, deci nu se poate autentifica
            _sistem = (await ContAsync("sistem@greenloot.test", "Sistem", "GreenLoot", RolUtilizator.SISTEM, 1, inceput, null)).Id;

            foreach (var i in Institutii)
            {
                var institutie = new Institutie { Denumire = i.Denumire, Cui = i.Cui, Acreditata = i.Acreditata, EmailContact = i.Email };
                db.Institutii.Add(institutie);
                await db.SaveChangesAsync();
                _institutii[i.K] = institutie.Id;
            }

            // ---------- evenimentele ----------
            foreach (var c in Coordonatori)
            {
                var la = CreareCoordonator(c);
                Planifica(la, () => CoordonatorAsync(c, la));
                if (c.Status != StatusCerereCoordonator.IN_ASTEPTARE)
                {
                    Planifica(la.AddDays(1), () => DecizieCerereAsync(c));
                }
            }

            foreach (var v in Voluntari)
            {
                var la = CreareVoluntar(v);
                Planifica(la, () => VoluntarAsync(v, la));
            }

            foreach (var a in Actiuni)
            {
                PlanificaActiunea(a, momente[a.K]);
            }

            foreach (var (a, p, la) in inscrieri)
            {
                Planifica(la, () => InscrieAsync(a, p));
                if (p.Decizie is 'R' or 'T')
                {
                    var m = momente[a.K];
                    var retras = p.Decizie == 'T' ? m.Inceput.AddHours(-10) : Min(m.Inceput.AddDays(-3), acum.AddHours(-2));
                    if (retras <= la)
                    {
                        retras = la.AddHours(1);
                    }
                    Planifica(retras, () => RetrageAsync(a, p, retras));
                }
            }

            // în ordinea în care s-ar fi întâmplat în aplicație
            foreach (var (la, _, necitit, fa) in _evenimente.OrderBy(e => e.La).ThenBy(e => e.Ordine).ToList())
            {
                await fa();
                await SalveazaAsync(la, necitit);
            }

            await ObiectiveRegiuniAsync();
            await CapacitateContainerAsync();
        }

        // ---------- planificarea ----------

        private sealed record MomenteActiune(DateTime Creata, DateTime? Aprobata, DateTime Inceput, DateTime Sfarsit, DateTime? Validata);

        private MomenteActiune Momente(Act a)
        {
            DateTime inceput, sfarsit;
            if (a.Tip == TipActiune.Incheiata)
            {
                sfarsit = Zi(a.Cand).AddHours(a.Ora + a.Ore);
                inceput = sfarsit.AddHours(-a.Ore);
            }
            else
            {
                inceput = Zi(a.Cand).AddHours(a.Ora);
                sfarsit = inceput.AddHours(a.Ore);
            }

            var creata = a.Tip is TipActiune.Trecuta or TipActiune.Incheiata
                ? inceput.AddDays(-21)
                : Min(inceput.AddDays(-21), acum.AddDays(-3));

            // propunerile care așteaptă moderarea sunt trimise de curând
            if (a.Status == StatusActiune.PROPUSA)
            {
                creata = acum.AddDays(a.Coord == "mihai" ? -2 : -1).AddHours(-3);
            }
            else if (a.Status == StatusActiune.RESPINSA)
            {
                creata = acum.AddDays(-6);
            }

            var aprobata = a.Status is StatusActiune.PROPUSA or StatusActiune.RESPINSA ? (DateTime?)null : creata.AddDays(1);
            var validata = a.Tip == TipActiune.Trecuta ? sfarsit.AddDays(a.ZileValidare) : (DateTime?)null;
            return new MomenteActiune(creata, aprobata, inceput, sfarsit, validata);
        }

        // înscrierile vin după aprobare, câte una la câteva ore, și se termină cu o zi înainte de acțiune
        private DateTime MomentInscriere(MomenteActiune m, int j, int n)
        {
            var la = (m.Aprobata ?? m.Creata).AddHours(10 + 17 * j);
            var limita = Min(m.Inceput.AddDays(-1), acum.AddHours(-2));
            return la <= limita ? la : limita.AddHours(-(n - j));
        }

        private void PlanificaActiunea(Act a, MomenteActiune m)
        {
            Planifica(m.Creata, () => CreeazaActiuneaAsync(a, m));

            if (a.Status == StatusActiune.RESPINSA)
            {
                Planifica(m.Creata.AddDays(1), () => RespingeAsync(a));
                return;
            }
            if (m.Aprobata is not { } aprobata)
            {
                return;
            }
            Planifica(aprobata, () => AprobaAsync(a));

            if (a.Status == StatusActiune.ANULATA)
            {
                var la = acum.AddDays(-1);
                Planifica(la, () => AnuleazaAsync(a, m, la));
                return;
            }
            if (a.Tip == TipActiune.Viitoare)
            {
                return;
            }

            // jobul de statusuri: reamintirea cu 24 h înainte, încheierea, reamintirile de validare, NEVALIDATA
            Planifica(m.Inceput.AddHours(-23), () => ReamintesteInscrisilorAsync(a));
            var pendinte = a.Tip == TipActiune.Incheiata && a.Status == StatusActiune.DESFASURATA;
            Planifica(m.Sfarsit.AddMinutes(2), () => IncheieAsync(a), necitit: pendinte);

            var pana = m.Validata ?? acum;
            if (pana > m.Sfarsit.AddDays(3))
            {
                Planifica(m.Sfarsit.AddDays(3).AddMinutes(2), () => ReamintesteValidareaAsync(a, aDoua: false));
            }
            if (pana > m.Sfarsit.AddDays(6))
            {
                Planifica(m.Sfarsit.AddDays(6).AddMinutes(2), () => ReamintesteValidareaAsync(a, aDoua: true));
            }
            if (pana > m.Sfarsit.AddDays(7))
            {
                Planifica(m.Sfarsit.AddDays(7).AddMinutes(2), () => NevalidataAsync(a), necitit: a.Tip == TipActiune.Incheiata);
            }

            if (m.Validata is { } validata)
            {
                Planifica(validata, () => ValideazaAsync(a, validata));
                var j = 0;
                foreach (var f in a.Feedback ?? Array.Empty<(string Vol, short Nota, string? Comentariu)>())
                {
                    var la = validata.AddDays(1).AddHours(4 * j++);
                    Planifica(la, () => EvalueazaAsync(a, f.Vol, f.Nota, f.Comentariu, la));
                }
            }
        }

        private void Planifica(DateTime la, Func<Task> fa, bool necitit = false) =>
            _evenimente.Add((la, _evenimente.Count, necitit, fa));

        // ---------- evenimentele ----------

        private async Task CoordonatorAsync(Coord c, DateTime la)
        {
            var cont = await ContAsync(c.Email, c.Prenume, c.Nume, RolUtilizator.COORDONATOR, c.Oras, la, ParolaDemo);
            _conturi[c.K] = cont.Id;
            db.ProfiluriCoordonator.Add(new ProfilCoordonator
            {
                UtilizatorId = cont.Id,
                InstitutieId = _institutii[c.Inst],
                StatusCerere = StatusCerereCoordonator.IN_ASTEPTARE
            });
        }

        private async Task DecizieCerereAsync(Coord c)
        {
            var id = _conturi[c.K];
            var profil = await db.ProfiluriCoordonator.SingleAsync(p => p.UtilizatorId == id);
            if (c.Status == StatusCerereCoordonator.APROBAT)
            {
                profil.StatusCerere = StatusCerereCoordonator.APROBAT;
                profil.AprobatDeId = _admin;
                db.Jurnalizeaza(_admin, OperatiiAudit.AprobareCoordonator, EntitatiAudit.ProfilCoordonator, id);
                Notifica(id, TipNotificare.CerereAprobata,
                    "Cererea ta de cont de coordonator a fost aprobată. Te poți autentifica și poți propune acțiuni.",
                    "/coordonator");
            }
            else
            {
                profil.StatusCerere = StatusCerereCoordonator.RESPINS;
                db.Jurnalizeaza(_admin, OperatiiAudit.RespingereCoordonator, EntitatiAudit.ProfilCoordonator, id,
                    new { motiv = MotivCerereRespinsa });
                Notifica(id, TipNotificare.CerereRespinsa,
                    $"Cererea ta de cont de coordonator a fost respinsă. Motiv: {MotivCerereRespinsa}. " +
                    "Poți trimite o cerere nouă.", null);
            }
        }

        private async Task VoluntarAsync(Vol v, DateTime la)
        {
            var cont = await ContAsync(v.Email, v.Prenume, v.Nume, RolUtilizator.VOLUNTAR, v.Oras, la, ParolaDemo);
            _conturi[v.K] = cont.Id;
            db.ProfiluriVoluntar.Add(new ProfilVoluntar { UtilizatorId = cont.Id });
        }

        private Task CreeazaActiuneaAsync(Act a, MomenteActiune m)
        {
            var actiune = new Actiune
            {
                CoordonatorId = _conturi[a.Coord],
                OrasId = a.Oras,
                Titlu = a.Titlu,
                Descriere = a.Descriere,
                Instructiuni = a.Instructiuni,
                Echipament = a.Echipament,
                Tinuta = a.Tinuta,
                Lat = a.Lat,
                Lng = a.Lng,
                Inceput = m.Inceput,
                Sfarsit = m.Sfarsit,
                NrLocuri = a.Locuri,
                Status = StatusActiune.PROPUSA,
                Slug = $"{a.Slug}-{m.Inceput:ddMM}",
                SecretQr = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                CreataLa = m.Creata
            };
            foreach (var material in a.Materiale)
            {
                actiune.Materiale.Add(new ActiuneMaterial { MaterialId = material });
            }
            db.Actiuni.Add(actiune);
            _actiuni[a.K] = actiune;
            return Task.CompletedTask;
        }

        private Task AprobaAsync(Act a)
        {
            var actiune = _actiuni[a.K];
            actiune.Status = StatusActiune.APROBATA;
            db.Jurnalizeaza(_admin, OperatiiAudit.AprobareActiune, EntitatiAudit.Actiune, actiune.Id);
            Notifica(actiune.CoordonatorId, TipNotificare.ActiuneAprobata,
                $"Acțiunea „{actiune.Titlu}” a fost aprobată și apare în lista publică.", $"/a/{actiune.Slug}");
            return Task.CompletedTask;
        }

        private Task RespingeAsync(Act a)
        {
            var actiune = _actiuni[a.K];
            actiune.Status = StatusActiune.RESPINSA;
            db.Jurnalizeaza(_admin, OperatiiAudit.RespingereActiune, EntitatiAudit.Actiune, actiune.Id, new { motiv = a.Motiv });
            Notifica(actiune.CoordonatorId, TipNotificare.ActiuneRespinsa,
                $"Acțiunea „{actiune.Titlu}” a fost respinsă. Motiv: {a.Motiv}. O poți modifica și retrimite.",
                $"/coordonator/actiune/{actiune.Id}/modifica");
            return Task.CompletedTask;
        }

        private Task InscrieAsync(Act a, Part p)
        {
            var actiune = _actiuni[a.K];
            var inscriere = new Inscriere { ActiuneId = actiune.Id, VoluntarId = _conturi[p.Vol] };
            db.Inscrieri.Add(inscriere);
            _inscrieri[(a.K, p.Vol)] = inscriere;
            Notifica(inscriere.VoluntarId, TipNotificare.InscriereConfirmata,
                $"Te-ai înscris la „{actiune.Titlu}”. Primești o reamintire cu o zi înainte.", $"/a/{actiune.Slug}");
            return Task.CompletedTask;
        }

        private Task RetrageAsync(Act a, Part p, DateTime la)
        {
            var inscriere = _inscrieri[(a.K, p.Vol)];
            inscriere.Status = StatusInscriere.RETRAS;
            inscriere.RetrasLa = la;
            return Task.CompletedTask;
        }

        private async Task ReamintesteInscrisilorAsync(Act a)
        {
            var actiune = _actiuni[a.K];
            var inscrisi = _inscrieri.Where(i => i.Key.Actiune == a.K && i.Value.Status == StatusInscriere.INSCRIS)
                .Select(i => i.Value.VoluntarId).ToList();
            if (inscrisi.Count == 0)
            {
                return;
            }

            var oras = (await db.Orase.SingleAsync(o => o.Id == actiune.OrasId)).Nume;
            foreach (var voluntarId in inscrisi)
            {
                Notifica(voluntarId, TipNotificare.ReamintireActiune,
                    $"Reamintire: „{actiune.Titlu}” ({oras}) începe în mai puțin de 24 de ore. " +
                    "Verifică ora și punctul de întâlnire.", $"/a/{actiune.Slug}");
            }
            db.Jurnalizeaza(_sistem, OperatiiAudit.ReamintireInscrisi, EntitatiAudit.Actiune, actiune.Id,
                new { inscrisi = inscrisi.Count });
        }

        private Task IncheieAsync(Act a)
        {
            var actiune = _actiuni[a.K];
            actiune.Status = StatusActiune.DESFASURATA;
            db.Jurnalizeaza(_sistem, OperatiiAudit.ActiuneDesfasurata, EntitatiAudit.Actiune, actiune.Id,
                new { sfarsit = actiune.Sfarsit.LaUtc() });
            Notifica(actiune.CoordonatorId, TipNotificare.ActiuneIncheiata,
                $"Acțiunea „{actiune.Titlu}” s-a încheiat. Valideaz-o în cel mult 7 zile, " +
                "ca voluntarii să-și primească punctele.", $"/coordonator/validare/{actiune.Id}");
            return Task.CompletedTask;
        }

        private Task ReamintesteValidareaAsync(Act a, bool aDoua)
        {
            var actiune = _actiuni[a.K];
            var mesaj = aDoua
                ? $"Termenul de validare pentru „{actiune.Titlu}” expiră în mai puțin de o zi. " +
                  "După aceea, acțiunea o validează administratorul."
                : $"Au trecut 3 zile de la „{actiune.Titlu}”. Mai ai 4 zile să validezi participarea voluntarilor.";
            Notifica(actiune.CoordonatorId, TipNotificare.ReamintireValidare, mesaj, $"/coordonator/validare/{actiune.Id}");
            db.Jurnalizeaza(_sistem, aDoua ? OperatiiAudit.ReamintireValidare6 : OperatiiAudit.ReamintireValidare3,
                EntitatiAudit.Actiune, actiune.Id);
            return Task.CompletedTask;
        }

        private Task NevalidataAsync(Act a)
        {
            var actiune = _actiuni[a.K];
            actiune.Status = StatusActiune.NEVALIDATA;
            db.Jurnalizeaza(_sistem, OperatiiAudit.ActiuneNevalidata, EntitatiAudit.Actiune, actiune.Id,
                new { sfarsit = actiune.Sfarsit.LaUtc(), termenZile = 7 });
            Notifica(actiune.CoordonatorId, TipNotificare.ActiuneNevalidata,
                $"Termenul de validare pentru „{actiune.Titlu}” a trecut. Acțiunea o validează acum administratorul.",
                "/coordonator");
            Notifica(_admin, TipNotificare.ActiuneNevalidata,
                $"Acțiunea „{actiune.Titlu}” nu a fost validată în 7 zile și așteaptă validarea ta.", "/admin/moderare");
            return Task.CompletedTask;
        }

        // aceiași pași ca ValidareService (W09): decizii → SaveChanges → recunoașteri → SaveChanges →
        // motorul de gamificare → acțiunea VALIDATA + jurnal → SaveChanges
        private async Task ValideazaAsync(Act a, DateTime la)
        {
            var actiune = _actiuni[a.K];
            var prezenti = 0;
            var absenti = 0;
            foreach (var p in a.Participanti)
            {
                var inscriere = _inscrieri[(a.K, p.Vol)];
                if (p.Decizie == 'P')
                {
                    inscriere.Status = StatusInscriere.VALIDAT;
                    inscriere.OreValidate = p.Ore;
                    prezenti++;
                }
                else if (p.Decizie == 'A')
                {
                    inscriere.Status = StatusInscriere.ABSENT;
                    absenti++;
                }
            }
            foreach (var (material, kg) in a.Kg ?? Array.Empty<(int Material, decimal Kg)>())
            {
                db.Cantitati.Add(new Cantitate { ActiuneId = actiune.Id, MaterialId = material, Kg = kg });
            }
            await SalveazaAsync(la);

            var recunoasteri = a.Recunoasteri ?? Array.Empty<(string Vol, string? Mesaj)>();
            foreach (var (vol, mesaj) in recunoasteri)
            {
                var inscriere = _inscrieri[(a.K, vol)];
                var expira = la.AddDays(_p.BoostZile);
                db.Recunoasteri.Add(new Recunoastere
                {
                    InscriereId = inscriere.Id,
                    VoluntarId = inscriere.VoluntarId,
                    Mesaj = mesaj,
                    Procent = (short)_p.BoostProcent,
                    AcordataLa = la,
                    ExpiraLa = expira
                });
                Notifica(inscriere.VoluntarId, TipNotificare.RecunoasterePrimita,
                    $"Ai primit o recunoaștere pentru „{actiune.Titlu}”: boost +{_p.BoostProcent}% XP " +
                    $"la următoarea acțiune, valabil până pe {expira:dd.MM.yyyy}.", "/containerul-meu");
            }
            if (recunoasteri.Length > 0)
            {
                await SalveazaAsync(la);
            }

            await gamificare.AplicaValidareAsync(actiune.Id);

            var statusAnterior = actiune.Status;
            actiune.Status = StatusActiune.VALIDATA;
            actiune.ValidataLa = la;
            var autor = a.DeAdmin ? _admin : actiune.CoordonatorId;
            db.Jurnalizeaza(autor, a.DeAdmin ? OperatiiAudit.ValidareActiuneAdmin : OperatiiAudit.ValidareActiune,
                EntitatiAudit.Actiune, actiune.Id,
                new { prezenti, absenti, recunoasteri = recunoasteri.Length, statusAnterior = statusAnterior.ToString() });
            if (a.DeAdmin)
            {
                Notifica(actiune.CoordonatorId, TipNotificare.ActiuneValidata,
                    $"Administratorul a validat acțiunea „{actiune.Titlu}”.", "/coordonator");
            }
        }

        // ca EvaluariService: evaluarea și XP-ul (+BONUS_FEEDBACK) la același SaveChanges
        private async Task EvalueazaAsync(Act a, string vol, short nota, string? comentariu, DateTime la)
        {
            var inscriere = _inscrieri[(a.K, vol)];
            db.Feedbackuri.Add(new Feedback { InscriereId = inscriere.Id, Nota = nota, Comentariu = comentariu, CreatLa = la });
            await gamificare.AplicaFeedbackAsync(inscriere.Id);
        }

        private Task AnuleazaAsync(Act a, MomenteActiune m, DateTime la)
        {
            var actiune = _actiuni[a.K];
            var motiv = a.MotivAnulare ?? MotivAnulare.ALTUL;
            actiune.Status = StatusActiune.ANULATA;
            actiune.AnulataLa = la;
            actiune.MotivAnulare = motiv;
            db.Jurnalizeaza(actiune.CoordonatorId, OperatiiAudit.AnulareActiune, EntitatiAudit.Actiune, actiune.Id,
                new { motiv = motiv.ToString(), oreInainte = (int)Math.Floor((m.Inceput - la).TotalHours) });

            var eticheta = motiv switch
            {
                MotivAnulare.METEO => "condiții meteo",
                MotivAnulare.FORTA_MAJORA => "forță majoră",
                _ => "alt motiv"
            };
            foreach (var inscriere in _inscrieri.Where(i => i.Key.Actiune == a.K && i.Value.Status == StatusInscriere.INSCRIS))
            {
                Notifica(inscriere.Value.VoluntarId, TipNotificare.ActiuneAnulata,
                    $"Acțiunea „{actiune.Titlu}”, la care erai înscris, a fost anulată de organizator. Motiv: {eticheta}.",
                    "/actiunile-mele");
            }
            return Task.CompletedTask;
        }

        // ---------- utilitare ----------

        private void Notifica(Guid utilizatorId, string tip, string mesaj, string? link) =>
            db.Notificari.Add(new Notificare { UtilizatorId = utilizatorId, Tip = tip, Mesaj = mesaj, Link = link });

        // Tot ce s-a adăugat în eveniment primește momentul lui: tranzacții, notificări, insigne, jurnal.
        // Notificările mai vechi de 36 de ore sunt citite, cu excepția celor care așteaptă o acțiune (necitit).
        private async Task SalveazaAsync(DateTime la, bool necitit = false)
        {
            foreach (var intrare in db.ChangeTracker.Entries().Where(e => e.State == EntityState.Added))
            {
                switch (intrare.Entity)
                {
                    case TranzactiePuncte t:
                        t.CreataLa = la;
                        break;
                    case Notificare n:
                        n.CreataLa = la;
                        n.Citita = !necitit && la < acum.AddHours(-36);
                        break;
                    case InsignaObtinuta o:
                        o.ObtinutaLa = la;
                        break;
                    case JurnalAudit j:
                        j.La = la;
                        break;
                    case Inscriere i:
                        i.InscrisLa = la;
                        break;
                }
            }
            await db.SaveChangesAsync();
        }

        private async Task<ApplicationUser> ContAsync(string email, string prenume, string nume, RolUtilizator rol,
            int orasId, DateTime la, string? parola)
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
                ConsimtamantLa = la,
                CreatLa = la
            };
            var rezultat = parola is null ? await useri.CreateAsync(cont) : await useri.CreateAsync(cont, parola);
            if (!rezultat.Succeeded)
            {
                var erori = string.Join("; ", rezultat.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Contul demo {email} nu a putut fi creat: {erori}");
            }
            return cont;
        }

        // obiectivul anual = kg validate în ultimele 12 luni / procentul dorit pe hartă, rotunjit în sus la 5 kg.
        // Sudul Transilvaniei pornește de la ~58%, ca butoiul să crească vizibil după validarea acțiunii A.
        private async Task ObiectiveRegiuniAsync()
        {
            var procente = new Dictionary<int, decimal> { [1] = 0.64m, [2] = 0.41m, [3] = 0.58m, [4] = 0.27m };
            var deLa = acum.AddMonths(-12);
            var kg = await db.Cantitati
                .Where(c => c.Actiune.Status == StatusActiune.VALIDATA && c.Actiune.Inceput >= deLa)
                .GroupBy(c => c.Actiune.Oras.RegiuneId)
                .Select(g => new { RegiuneId = g.Key, Kg = g.Sum(c => c.Kg) })
                .ToDictionaryAsync(x => x.RegiuneId, x => x.Kg);

            foreach (var r in await db.Regiuni.ToListAsync())
            {
                if (procente.TryGetValue(r.Id, out var procent) && kg.TryGetValue(r.Id, out var total) && total > 0)
                {
                    r.ObiectivKgAnual = (int)(Math.Ceiling(total / procent / 5m) * 5m);
                }
            }
            await db.SaveChangesAsync();
        }

        // „zc+7” = 7 zile după Ziua Curățeniei, „now-12” = acum 12 zile (ziua, la ora 00:00 UTC)
        // În demo containerul are 30 de sticle, ca golirea să coincidă cu trecerea Anei la nivelul 3 (scenariul 9):
        // 20 de sticle la început, 29 după A (+9), 35 după B (+6) → se golește, rămân 5. Valoarea din raport e 100.
        private async Task CapacitateContainerAsync()
        {
            var parametru = await db.ParametriGamificare.SingleAsync(x => x.Cheie == "CAPACITATE_CONTAINER");
            parametru.Valoare = 30m;
            await db.SaveChangesAsync();
        }

        private DateTime Zi(string cand) => cand.StartsWith("zc")
            ? (_ziuaCurateniei ??= ZiuaCurateniei(acum)).AddDays(int.Parse(cand[2..]))
            : acum.Date.AddDays(int.Parse(cand[3..]));

        // a treia sâmbătă din septembrie (Ziua de Curățenie Națională), cea mai recentă dinainte de azi
        private static DateTime ZiuaCurateniei(DateTime acum)
        {
            for (var an = acum.Year; ; an--)
            {
                var ziua = new DateTime(an, 9, 1, 0, 0, 0, DateTimeKind.Utc);
                while (ziua.DayOfWeek != DayOfWeek.Saturday)
                {
                    ziua = ziua.AddDays(1);
                }
                ziua = ziua.AddDays(14);
                if (ziua < acum.Date)
                {
                    return ziua;
                }
            }
        }

        private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    }
}
