namespace GreenLoot.Application.ContulMeu;

// Limita de încercări la schimbarea parolei (SEC-14): cel mult „maxim” încercări cu parola curentă greșită
// într-o fereastră, per cont. Starea e în memoria procesului API-ului, deci se pierde la repornirea lui.
// Nu atinge baza de date, ca să poată fi verificată singură (LimitaIncercariParolaTests).
public sealed class LimitaIncercariParola(int maxim, TimeSpan fereastra)
{
    // când s-au strâns atâtea intrări, cele cărora le-a expirat fereastra se uită: altfel numărul lor
    // nu făcea decât să crească, cu câte una pentru fiecare cont care a greșit vreodată parola curentă
    private const int PragCuratare = 256;

    private readonly object blocare = new();
    private readonly Dictionary<Guid, (int Numar, DateTime DeLa)> incercari = [];

    // ia un loc din cele „maxim” ale ferestrei (fereastra începe la prima încercare greșită din ea):
    // null cât mai sunt locuri, altfel momentul de la care se eliberează
    public DateTime? Rezerva(Guid cont, DateTime acum)
    {
        lock (blocare)
        {
            CurataExpiratele(acum);

            if (!incercari.TryGetValue(cont, out var stare) || acum - stare.DeLa >= fereastra)
            {
                stare = (0, acum);
            }

            if (stare.Numar >= maxim)
            {
                return stare.DeLa + fereastra;
            }

            incercari[cont] = (stare.Numar + 1, stare.DeLa);
            return null;
        }
    }

    // parola curentă a fost dovedită corectă, sau verificarea ei nu s-a făcut: numărătoarea pornește de la zero
    public void Elibereaza(Guid cont)
    {
        lock (blocare)
        {
            incercari.Remove(cont);
        }
    }

    // câte încercări se numără acum pentru cont
    public int Numarate(Guid cont, DateTime acum)
    {
        lock (blocare)
        {
            return incercari.TryGetValue(cont, out var stare) && acum - stare.DeLa < fereastra ? stare.Numar : 0;
        }
    }

    // câte intrări se țin în memorie (pentru verificări)
    public int Intrari
    {
        get
        {
            lock (blocare)
            {
                return incercari.Count;
            }
        }
    }

    private void CurataExpiratele(DateTime acum)
    {
        if (incercari.Count < PragCuratare)
        {
            return;
        }

        foreach (var cont in incercari.Where(p => acum - p.Value.DeLa >= fereastra).Select(p => p.Key).ToList())
        {
            incercari.Remove(cont);
        }
    }
}
