using GreenLoot.Application.Common;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Gamificare;

// Indicele de fiabilitate (raport, 3.5.7), o singură implementare pentru toți cei care îl folosesc:
// pagina de progres (ProgresService) și insigna „De încredere” (GamificareService.EvalueazaInsigne),
// cu aceleași filtre, deci valoarea afișată e cea folosită la insigne (CR-1.7).
// R = (V + 1) / (V + A + 0,5·T + 1), pe ultimele 10 înscrieri încheiate, unde
// T = retrageri cu mai puțin de 24 h înainte de început, inclusiv cele urmate de o reînscriere.
public static class Fiabilitate
{
    public const int Fereastra = 10;

    // o înscriere încheiată, cu datele de care are nevoie calculul
    public sealed class InscriereIncheiata
    {
        public StatusInscriere Status { get; init; }
        public DateTime? RetrasLa { get; init; }
        public DateTime Inceput { get; init; }
    }

    // ultimele înscrieri încheiate ale voluntarului, de la cea mai nouă acțiune: acțiunea a început,
    // iar înscrierea e validată, absentă sau are înregistrată o retragere târzie (cu mai puțin de 24 h
    // înainte de început). Retragerea târzie se recunoaște după data ei (RetrasLa), nu după statusul
    // curent: la reînscriere retras_la nu se șterge (SEC-15), deci rămâne de numărat și după ce
    // înscrierea a devenit din nou validată sau absentă. Aceeași limită ca în InscrieriService.RetrageAsync.
    public static Task<List<InscriereIncheiata>> IncarcaAsync(
        IGreenLootDbContext db, Guid voluntarId, DateTime acum, CancellationToken ct = default)
    {
        var inceputPanaLa = acum;
        return db.Inscrieri
            .AsNoTracking()
            .Where(i => i.VoluntarId == voluntarId
                        && i.Actiune.Inceput <= inceputPanaLa
                        && (i.Status == StatusInscriere.VALIDAT
                            || i.Status == StatusInscriere.ABSENT
                            || i.RetrasLa > i.Actiune.Inceput.AddHours(-24)))
            .OrderByDescending(i => i.Actiune.Inceput)
            .Take(Fereastra)
            .Select(i => new InscriereIncheiata
            {
                Status = i.Status,
                RetrasLa = i.RetrasLa,
                Inceput = i.Actiune.Inceput
            })
            .ToListAsync(ct);
    }

    public static decimal Calculeaza(IEnumerable<InscriereIncheiata> inscrieri)
    {
        decimal v = 0, a = 0, t = 0;
        foreach (var i in inscrieri)
        {
            if (i.Status == StatusInscriere.VALIDAT)
            {
                v++;
            }
            else if (i.Status == StatusInscriere.ABSENT)
            {
                a++;
            }

            // retragerea târzie se numără după data înregistrată, indiferent de statusul de acum:
            // o înscriere retrasă târziu și apoi reînscrisă și validată e deopotrivă o prezență
            // și o retragere târzie (SEC-15)
            if (i.RetrasLa > i.Inceput.AddHours(-24))
            {
                t++;
            }
        }

        return (v + 1) / (v + a + 0.5m * t + 1);
    }

    public static async Task<decimal> IndiceAsync(
        IGreenLootDbContext db, Guid voluntarId, DateTime acum, CancellationToken ct = default) =>
        Calculeaza(await IncarcaAsync(db, voluntarId, acum, ct));
}
