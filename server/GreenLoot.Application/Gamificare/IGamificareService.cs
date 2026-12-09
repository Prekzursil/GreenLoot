namespace GreenLoot.Application.Gamificare;

// Motorul de Gamificare (raport, 3.5 și 7). Nicio metodă nu apelează SaveChanges:
// apelantul salvează, în aceeași tranzacție cu operația care a declanșat evenimentul.
public interface IGamificareService
{
    // E7: XP, Frunze, boost-ul de recunoaștere, insignele și notificările pentru o acțiune validată.
    // Se apelează după ce înscrierile sunt VALIDAT / ABSENT și salvate.
    Task AplicaValidareAsync(Guid actiuneId, CancellationToken ct = default);

    // E10: XP-ul pentru feedback. Se apelează după ce feedback-ul a fost adăugat.
    Task AplicaFeedbackAsync(Guid inscriereId, CancellationToken ct = default);

    // Evaluează insignele EPIC 1 ale unui voluntar și adaugă doar insignele noi.
    // De apelat după SaveChanges-ul operației (de ex. după acordarea unei recunoașteri, pentru „Apreciat”),
    // apoi încă un SaveChanges, în aceeași tranzacție.
    Task EvalueazaInsigneAsync(Guid voluntarId, CancellationToken ct = default);
}
