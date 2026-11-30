namespace GreenLoot.Application.Gamificare;

// Motorul de gamificare: calculează și scrie punctele pentru o acțiune validată.
//
// Contract (validarea Dariei + XP-ul Alexiei):
// 1. Se apelează în tranzacția validării, DUPĂ ce înscrierile au fost marcate VALIDAT / ABSENT,
//    cu orele completate și salvate (SaveChanges), și ÎNAINTE ca acțiunea să treacă în VALIDATA.
// 2. Doar adaugă înregistrări în DbContext. NU apelează SaveChanges și NU deschide tranzacții:
//    apelantul face SaveChanges + Commit, ca validarea și punctele să fie atomice.
// 3. Se apelează o singură dată pe acțiune. Garanția vine de la apelant (doar din DESFASURATA).
public interface IGamificareService
{
    Task AplicaValidareAsync(Guid actiuneId, CancellationToken ct = default);
}