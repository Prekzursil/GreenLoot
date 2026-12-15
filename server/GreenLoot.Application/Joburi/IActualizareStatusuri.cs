namespace GreenLoot.Application.Joburi;

// Schimbările de status care depind doar de trecerea timpului (raport, 8.4):
// APROBATA devine DESFASURATA după ora de sfârșit, iar DESFASURATA devine NEVALIDATA
// dacă nu a fost validată în 7 zile de la sfârșit. Tot aici pleacă reamintirile (E2, CF-C07).
public interface IActualizareStatusuri
{
    Task<RezultatActualizare> RuleazaAsync(DateTime acum, CancellationToken ct = default);
}

public record RezultatActualizare(int Desfasurate, int Nevalidate, int Reamintiri = 0)
{
    public int Total => Desfasurate + Nevalidate + Reamintiri;
}
