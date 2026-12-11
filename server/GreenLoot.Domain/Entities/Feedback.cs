namespace GreenLoot.Domain.Entities;

// Evaluarea acțiunii de către voluntar (CF-V21): o singură dată pe participare validată,
// în cel mult 14 zile de la validare (trigger). Coordonatorul vede doar media și comentariile, fără autori.
public class Feedback
{
    public int Id { get; set; }

    public Guid InscriereId { get; set; }
    public Inscriere Inscriere { get; set; } = null!;

    public short Nota { get; set; }
    public string? Comentariu { get; set; }

    // administratorul poate ascunde un comentariu nepotrivit; nota rămâne în scor
    public bool Ascuns { get; set; }
    public DateTime CreatLa { get; set; } = DateTime.UtcNow;
}
