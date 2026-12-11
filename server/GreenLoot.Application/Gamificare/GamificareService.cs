using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Gamificare;

// Motorul de gamificare (raport, 3.5.4 și 8.2). Contractul e în IGamificareService:
// rulează în tranzacția validării, după ce înscrierile sunt VALIDAT / ABSENT și salvate,
// doar adaugă tranzacții în DbContext și nu apelează SaveChanges.
public class GamificareService(IGreenLootDbContext db, IConturiService conturi) : IGamificareService
{
    public async Task AplicaValidareAsync(Guid actiuneId, CancellationToken ct = default)
    {
        var actiune = await db.Actiuni
            .AsNoTracking()
            .Where(a => a.Id == actiuneId)
            .Select(a => new { a.Id, a.Titlu, a.Slug, a.OrasId, a.Inceput, a.Sfarsit })
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Acțiunea nu există.");

        var validate = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.ActiuneId == actiuneId && i.Status == StatusInscriere.VALIDAT)
            .Select(i => new { i.Id, i.VoluntarId, i.OreValidate })
            .ToListAsync(ct);

        // ABSENT nu primește XP (E8); fiabilitatea se calculează din istoric, la citire
        if (validate.Count == 0)
        {
            return;
        }

        var iduriInscrieri = validate.Select(i => i.Id).ToList();
        // EF.Constant generează un IN (...) simplu, ca în ConturiService.DateConturiAsync
        if (await db.TranzactiiPuncte.AnyAsync(t => EF.Constant(iduriInscrieri).Contains(t.InscriereId), ct))
        {
            throw new InvalidOperationException("Punctele pentru această acțiune au fost deja acordate.");
        }

        var p = await Parametri.IncarcaAsync(db, ct);

        // profilurile rămân blocate până la commit: două validări simultane pentru același voluntar
        // nu pot depăși împreună plafonul zilnic și nu pot folosi de două ori același boost.
        // Ordinea fixă evită blocajele reciproce.
        var iduriVoluntari = validate.Select(i => i.VoluntarId).Distinct().OrderBy(id => id).ToList();
        foreach (var id in iduriVoluntari)
        {
            await db.ProfiluriVoluntar
                .FromSql($"SELECT * FROM profil_voluntar WHERE utilizator_id = {id} FOR UPDATE")
                .ToListAsync(ct);
        }

        var conturiVoluntari = await conturi.DateConturiAsync(iduriVoluntari, ct);

        var totalKg = await db.Cantitati
            .Where(c => c.ActiuneId == actiuneId)
            .SumAsync(c => (decimal?)c.Kg, ct) ?? 0m;
        var kgPeParticipant = totalKg / validate.Count;

        var durataOre = (decimal)(actiune.Sfarsit - actiune.Inceput).TotalHours;
        var luna = Luna(actiune.Inceput);
        var ziInceput = actiune.Inceput.Date;
        var ziSfarsit = ziInceput.AddDays(1);
        var acum = DateTime.UtcNow;

        foreach (var inscriere in validate)
        {
            var v = inscriere.VoluntarId;

            // lunile cu participări validate (inclusiv aceasta), pentru seria lunară
            var inceputuri = await db.Inscrieri
                .Where(i => i.VoluntarId == v && i.Status == StatusInscriere.VALIDAT)
                .Select(i => i.Actiune.Inceput)
                .ToListAsync(ct);
            var serie = SerieLunara.PanaLa(inceputuri.Select(Luna), luna);

            var altele = await db.Inscrieri
                .CountAsync(i => i.VoluntarId == v && i.Status == StatusInscriere.VALIDAT && i.Id != inscriere.Id, ct);

            var xpZi = await db.TranzactiiPuncte
                .Where(t => t.UtilizatorId == v
                            && t.Moneda == MonedaPuncte.XP
                            && t.Inscriere.Actiune.Inceput >= ziInceput
                            && t.Inscriere.Actiune.Inceput < ziSfarsit)
                .SumAsync(t => (int?)t.Valoare, ct) ?? 0;

            var altOras = conturiVoluntari.TryGetValue(v, out var cont) && cont.OrasId != actiune.OrasId;

            var boost = await CelMaiVechiBoostDisponibilAsync(v, inscriere.Id, actiune.Inceput, ct);

            var rezultat = CalculXp.Calculeaza(new IntrareCalcul(
                OreValidate: inscriere.OreValidate ?? 0m,
                DurataOre: durataOre,
                Serie: serie,
                PrimaParticipare: altele == 0,
                AltOras: altOras,
                KgPeParticipant: kgPeParticipant,
                XpDejaInZi: xpZi,
                ProcentBoost: boost?.Procent), p);

            TranzactiePuncte? tranzactieBoost = null;
            foreach (var (motiv, xp) in rezultat.Xp)
            {
                var tranzactie = new TranzactiePuncte
                {
                    UtilizatorId = v,
                    InscriereId = inscriere.Id,
                    Moneda = MonedaPuncte.XP,
                    Valoare = xp,
                    Motiv = motiv,
                    CreataLa = acum
                };
                db.TranzactiiPuncte.Add(tranzactie);

                if (motiv == MotivTranzactie.BONUS_RECUNOASTERE)
                {
                    tranzactieBoost = tranzactie;
                }
            }

            // boost-ul e consumat doar dacă a produs XP (plafonul zilnic îl poate reduce la 0);
            // TranzactieId se completează la SaveChanges, din navigare
            if (boost is not null && tranzactieBoost is not null)
            {
                db.FolosiriBoost.Add(new FolosireBoost
                {
                    RecunoastereId = boost.Id,
                    VoluntarId = v,
                    InscriereId = inscriere.Id,
                    Tranzactie = tranzactieBoost
                });
            }

            if (rezultat.Frunze > 0)
            {
                db.TranzactiiPuncte.Add(new TranzactiePuncte
                {
                    UtilizatorId = v,
                    InscriereId = inscriere.Id,
                    Moneda = MonedaPuncte.FRUNZE,
                    Valoare = rezultat.Frunze,
                    Motiv = MotivTranzactie.PARTICIPARE,
                    CreataLa = acum
                });
            }

            if (rezultat.TotalXp > 0)
            {
                db.Notificari.Add(new Notificare
                {
                    UtilizatorId = v,
                    Tip = TipNotificare.PuncteAcordate,
                    Mesaj = tranzactieBoost is null
                        ? $"Ai primit {rezultat.TotalXp} XP pentru „{actiune.Titlu}”."
                        : $"Ai primit {rezultat.TotalXp} XP pentru „{actiune.Titlu}”, inclusiv boost-ul de recunoaștere.",
                    Link = "/containerul-meu",
                    CreataLa = acum
                });
            }
        }

        // insignele se evaluează după tranzacții (3.5.4, EvalueazaInsigne)
        foreach (var v in iduriVoluntari)
        {
            await EvalueazaInsigneAsync(v, ct);
        }
    }

    // E10: +BONUS_FEEDBACK XP, o singură dată pe participare (feedback.inscriere_id e UNIQUE).
    // Se apelează din serviciul de feedback, în aceeași tranzacție, după ce feedback-ul a fost adăugat.
    public async Task AplicaFeedbackAsync(Guid inscriereId, CancellationToken ct = default)
    {
        var inscriere = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.Id == inscriereId && i.Status == StatusInscriere.VALIDAT)
            .Select(i => new { i.Id, i.VoluntarId })
            .SingleOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("Feedback-ul se dă doar pentru o participare validată.");

        if (await db.TranzactiiPuncte.AnyAsync(t => t.InscriereId == inscriereId && t.Motiv == MotivTranzactie.FEEDBACK, ct))
        {
            return;
        }

        var p = await Parametri.IncarcaAsync(db, ct);
        if (p.BonusFeedback <= 0)
        {
            return;
        }

        db.TranzactiiPuncte.Add(new TranzactiePuncte
        {
            UtilizatorId = inscriere.VoluntarId,
            InscriereId = inscriere.Id,
            Moneda = MonedaPuncte.XP,
            Valoare = p.BonusFeedback,
            Motiv = MotivTranzactie.FEEDBACK,
            CreataLa = DateTime.UtcNow
        });
    }

    // Insignele EPIC 1 din 3.5.6. Adaugă doar insignele noi (revocarea vine cu anularea punctelor, EPIC 2).
    // Citește din baza de date, deci se apelează după ce înscrierile / recunoașterile au fost salvate.
    public async Task EvalueazaInsigneAsync(Guid voluntarId, CancellationToken ct = default)
    {
        var catalog = await db.Insigne
            .AsNoTracking()
            .Where(i => i.Epic == 1 && i.RolTinta == RolUtilizator.VOLUNTAR)
            .ToListAsync(ct);

        var detinute = (await db.InsigneObtinute
                .Where(o => o.UtilizatorId == voluntarId)
                .Select(o => o.InsignaId)
                .ToListAsync(ct))
            .Concat(db.InsigneObtinute.Local.Where(o => o.UtilizatorId == voluntarId).Select(o => o.InsignaId))
            .ToHashSet();

        var deVerificat = catalog.Where(i => !detinute.Contains(i.Id)).ToList();
        if (deVerificat.Count == 0)
        {
            return;
        }

        var participari = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId && i.Status == StatusInscriere.VALIDAT)
            .Select(i => new { i.ActiuneId, i.Actiune.OrasId, i.Actiune.Inceput, Ore = i.OreValidate ?? 0m })
            .ToListAsync(ct);

        if (participari.Count == 0)
        {
            return;
        }

        var obtinute = new HashSet<string>();

        if (participari.Count >= 1)
        {
            obtinute.Add(CoduriInsigne.PrimulPas);
        }

        if (participari.Select(x => x.OrasId).Distinct().Count() >= 3)
        {
            obtinute.Add(CoduriInsigne.Explorator);
        }

        // seria a ajuns la 3 cândva, nu neapărat acum
        var luni = participari.Select(x => Luna(x.Inceput)).Distinct().ToList();
        if (luni.Any(l => SerieLunara.PanaLa(luni, l) >= 3))
        {
            obtinute.Add(CoduriInsigne.Fidel);
        }

        if (participari.Sum(x => x.Ore) >= 50m)
        {
            obtinute.Add(CoduriInsigne.Neobosit);
        }

        if (participari.Any(x => EsteZiuaCurateniei(x.Inceput)))
        {
            obtinute.Add(CoduriInsigne.ZiuaCurateniei);
        }

        var recunoasteri = await db.Recunoasteri.CountAsync(r => r.VoluntarId == voluntarId && !r.Revocata, ct);
        if (recunoasteri >= 3)
        {
            obtinute.Add(CoduriInsigne.Apreciat);
        }

        if (participari.Count >= 5 && await FiabilitateAsync(voluntarId, ct) >= 0.9m)
        {
            obtinute.Add(CoduriInsigne.DeIncredere);
        }

        foreach (var (materialId, nr) in await ParticipariPeMaterialPrincipalAsync(participari.Select(x => x.ActiuneId).Distinct().ToList(), ct))
        {
            if (nr >= 5)
            {
                obtinute.Add(CoduriInsigne.Specialist(materialId));
            }
        }

        var acum = DateTime.UtcNow;
        foreach (var insigna in deVerificat.Where(i => obtinute.Contains(i.Cod)))
        {
            db.InsigneObtinute.Add(new InsignaObtinuta
            {
                UtilizatorId = voluntarId,
                InsignaId = insigna.Id,
                ObtinutaLa = acum
            });

            db.Notificari.Add(new Notificare
            {
                UtilizatorId = voluntarId,
                Tip = TipNotificare.InsignaObtinuta,
                Mesaj = $"Ai obținut insigna „{insigna.Nume}”.",
                Link = "/containerul-meu",
                CreataLa = acum
            });
        }
    }

    // CelMaiVechiBoostDisponibil(v, data(a)) din 3.5.4: nefolosit, nerevocat, valabil la data acțiunii,
    // primit la o participare anterioară (nu la aceasta). Triggerul t_folosire_boost_bi verifică din nou.
    private Task<Recunoastere?> CelMaiVechiBoostDisponibilAsync(Guid voluntarId, Guid inscriereId, DateTime inceput, CancellationToken ct) =>
        db.Recunoasteri
            .AsNoTracking()
            .Where(r => r.VoluntarId == voluntarId
                        && !r.Revocata
                        && r.InscriereId != inscriereId
                        && r.ExpiraLa >= inceput
                        && r.Inscriere.Actiune.Inceput < inceput
                        && !db.FolosiriBoost.Any(f => f.RecunoastereId == r.Id))
            .OrderBy(r => r.AcordataLa)
            .ThenBy(r => r.Id)
            .FirstOrDefaultAsync(ct);

    // Indicele de fiabilitate (3.5.7), pe ultimele 10 înscrieri încheiate:
    // R = (V + 1) / (V + A + 0,5·T + 1), T = retrageri cu mai puțin de 24 h înainte.
    private async Task<decimal> FiabilitateAsync(Guid voluntarId, CancellationToken ct)
    {
        var ultimele = await db.Inscrieri
            .AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId
                        && (i.Status == StatusInscriere.VALIDAT
                            || i.Status == StatusInscriere.ABSENT
                            || (i.Status == StatusInscriere.RETRAS && i.RetrasLa > i.Actiune.Inceput.AddHours(-24))))
            .OrderByDescending(i => i.Actiune.Inceput)
            .Take(10)
            .Select(i => i.Status)
            .ToListAsync(ct);

        decimal v = ultimele.Count(s => s == StatusInscriere.VALIDAT);
        decimal a = ultimele.Count(s => s == StatusInscriere.ABSENT);
        decimal t = ultimele.Count(s => s == StatusInscriere.RETRAS);
        return (v + 1) / (v + a + 0.5m * t + 1);
    }

    // Materialul principal al unei acțiuni: cel cu cele mai multe kg; fără cantități, singurul material vizat.
    private async Task<Dictionary<int, int>> ParticipariPeMaterialPrincipalAsync(List<Guid> iduriActiuni, CancellationToken ct)
    {
        var cantitati = await db.Cantitati
            .AsNoTracking()
            .Where(c => EF.Constant(iduriActiuni).Contains(c.ActiuneId) && c.Kg > 0)
            .Select(c => new { c.ActiuneId, c.MaterialId, c.Kg })
            .ToListAsync(ct);

        var vizate = await db.ActiuniMateriale
            .AsNoTracking()
            .Where(am => EF.Constant(iduriActiuni).Contains(am.ActiuneId))
            .Select(am => new { am.ActiuneId, am.MaterialId })
            .ToListAsync(ct);

        var rezultat = new Dictionary<int, int>();
        foreach (var actiuneId in iduriActiuni)
        {
            int? principal = cantitati
                .Where(c => c.ActiuneId == actiuneId)
                .OrderByDescending(c => c.Kg)
                .ThenBy(c => c.MaterialId)
                .Select(c => (int?)c.MaterialId)
                .FirstOrDefault();

            if (principal is null)
            {
                var materiale = vizate.Where(m => m.ActiuneId == actiuneId).Select(m => m.MaterialId).ToList();
                if (materiale.Count == 1)
                {
                    principal = materiale[0];
                }
            }

            if (principal is int m)
            {
                rezultat[m] = rezultat.GetValueOrDefault(m) + 1;
            }
        }

        return rezultat;
    }

    // a treia sâmbătă din septembrie (DOC7): sâmbăta dintre 15 și 21 septembrie
    private static bool EsteZiuaCurateniei(DateTime data) =>
        data.Month == 9 && data.DayOfWeek == DayOfWeek.Saturday && data.Day is >= 15 and <= 21;

    // prima zi a lunii (UTC)
    private static DateTime Luna(DateTime data) => new(data.Year, data.Month, 1, 0, 0, 0, DateTimeKind.Utc);
}

// Seria lunară: luni consecutive cu participare validată (raport, 3.5.4, ActualizeazaSeria).
// Se calculează din istoric, deci rămâne corectă și când validările vin în altă ordine decât acțiunile.
public static class SerieLunara
{
    // seria care se termină în luna dată (inclusiv)
    public static int PanaLa(IEnumerable<DateTime> luni, DateTime luna)
    {
        var set = luni.Select(l => (l.Year, l.Month)).ToHashSet();
        var serie = 0;
        var curenta = luna;
        while (set.Contains((curenta.Year, curenta.Month)))
        {
            serie++;
            curenta = curenta.AddMonths(-1);
        }

        return serie;
    }

    // seria „vie” azi: cea care se termină în luna curentă sau în luna trecută, altfel 0
    public static int Actuala(IEnumerable<DateTime> luni, DateTime azi)
    {
        var lista = luni.ToList();
        var lunaCurenta = new DateTime(azi.Year, azi.Month, 1);
        var serie = PanaLa(lista, lunaCurenta);
        return serie > 0 ? serie : PanaLa(lista, lunaCurenta.AddMonths(-1));
    }
}
