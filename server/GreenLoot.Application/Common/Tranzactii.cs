using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Common;

// Rulează o operație care trebuie să ajungă în baza de date totul sau nimic, cu reîncercare
// la erorile trecătoare ale MySQL (strategia e cea din Infrastructure: EnableRetryOnFailure).
public static class Tranzactii
{
    // Deschide o tranzacție, rulează corpul și face commit dacă corpul se termină normal.
    // Corpul face singur SaveChangesAsync; dacă aruncă o excepție, tranzacția se anulează și nu se salvează nimic.
    // De la a doua încercare contextul e curățat: entitățile adăugate sau modificate în încercarea eșuată
    // (înscriere, intrare în jurnal, notificare) nu se mai adaugă și la a doua, iar rândurile blocate
    // se recitesc cu valorile din baza de date.
    // Exemplu: await Tranzactii.CuReincercareAsync(db, async ct => { ...; await db.SaveChangesAsync(ct); return rezultat; }, ct);
    public static async Task<T> CuReincercareAsync<T>(IGreenLootDbContext db,
        Func<CancellationToken, Task<T>> corp, CancellationToken ct = default)
    {
        var strategie = db.Database.CreateExecutionStrategy();
        var incercare = 0;

        return await strategie.ExecuteAsync(async () =>
        {
            if (incercare++ > 0 && db is DbContext context)
            {
                context.ChangeTracker.Clear();
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var rezultat = await corp(ct);
            await tx.CommitAsync(ct);
            return rezultat;
        });
    }
}
