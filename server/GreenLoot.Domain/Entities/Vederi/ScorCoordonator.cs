using GreenLoot.Domain.Enums;

namespace GreenLoot.Domain.Entities.Vederi;

// v_scor_coordonator (raport, 3.5.9 și 6.6): scorul (0–100), rangul și componentele, pe ultimele 90 de zile.
// Sub 2 acțiuni validate: rang NOU și scor neutru 50. Doar citire.
public class ScorCoordonator
{
    public Guid CoordonatorId { get; set; }
    public long NrActiuniValidate { get; set; }
    public long NrNote { get; set; }
    public decimal? NotaMedie { get; set; }

    // componentele normalizate în [0, 1]
    public decimal Feedback { get; set; }
    public decimal Prezenta { get; set; }
    public decimal Promptitudine { get; set; }
    public decimal Revenire { get; set; }
    public decimal Volum { get; set; }

    public long Scor { get; set; }
    public RangCoordonator Rang { get; set; }
}
