using System.Collections.Concurrent;
using GreenLoot.Application.Auth;
using Microsoft.Extensions.Caching.Memory;

namespace GreenLoot.Infrastructure.Identity;

// Starea unui cont ținută în memorie (StareContActualaService): citită din baza de date la prima cerere a
// contului și ținută cât valabilitatea, scrisă deodată cu starea de după o schimbare pe care contul însuși a
// făcut-o (parola nouă) sau ștearsă după una făcută de administrator.
// O citire pornită înainte de o schimbare și terminată după ea poate aduce starea de dinainte. Pună în cache ar
// ține locul celei bune încă o valabilitate întreagă: după o schimbare de parolă tokenul proaspăt din răspuns ar
// primi 401, iar cel de dinainte ar trece. De aceea fiecare scriere sau ștergere trece contul la o generație
// nouă, iar o citire își pune rezultatul în cache numai dacă generația contului e aceeași ca atunci când a
// pornit. Hotărârea și așezarea se fac sub lacătul contului, pe care îl ia și orice scriere sau ștergere, ca
// între ele să nu mai intre una. (O simplă scriere după schimbare nu ajută: intrarea unei citiri în curs se
// așază în cache abia când citirea se termină și ia locul celei scrise între timp.)
public sealed class StareContCache(IMemoryCache cache, TimeSpan valabilitate)
{
    // generația contului: de câte ori a fost scris sau șters. Un obiect mic pe cont, care rămâne cât viața
    // procesului; lacătul lui păzește ce se pune în cache
    private sealed class Numaratoare
    {
        public int Generatia;
    }

    private readonly ConcurrentDictionary<Guid, Numaratoare> numaratori = new();

    // starea din cache; când nu e acolo, se citește din baza de date și se pune în cache cu valabilitatea, dacă
    // între timp contul n-a fost scris sau șters
    public async Task<StareCont?> ActualaAsync(
        Guid id, Func<Guid, CancellationToken, Task<StareCont?>> citeste, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Cheia(id), out Valoare? dinCache))
        {
            return dinCache?.Stare;
        }

        var numarator = Numaratorul(id);
        var laInceput = numarator.Generatia;                   // un int se citește întreg, fără lacăt
        var stare = await citeste(id, ct);

        lock (numarator)
        {
            if (numarator.Generatia == laInceput)
            {
                cache.Set(Cheia(id), new Valoare(stare), valabilitate);
            }
        }

        return stare;
    }

    // scrie starea dată în locul celei din cache, cu aceeași cheie și aceeași valabilitate ca o stare citită
    public void Scrie(Guid id, StareCont stare)
    {
        var numarator = Numaratorul(id);

        lock (numarator)
        {
            numarator.Generatia++;
            cache.Set(Cheia(id), new Valoare(stare), valabilitate);
        }
    }

    public void Sterge(Guid id)
    {
        var numarator = Numaratorul(id);

        lock (numarator)
        {
            numarator.Generatia++;
            cache.Remove(Cheia(id));
        }
    }

    private Numaratoare Numaratorul(Guid id) => numaratori.GetOrAdd(id, _ => new Numaratoare());

    private static string Cheia(Guid id) => $"stare-cont:{id}";

    // prin înveliș se poate memora în cache și „contul nu mai există"
    private sealed record Valoare(StareCont? Stare);
}
