using System.ComponentModel.DataAnnotations;

namespace GreenLoot.Application.Evaluari;

// evaluarea acțiunii de către voluntar (CF-V21, raport 3.5.9)
public class EvaluareRequest
{
    [Range(1, 5, ErrorMessage = "Alege o notă de la 1 la 5.")]
    public int Nota { get; set; }

    // aceeași limită ca în coloana feedback.comentariu
    [MaxLength(1000, ErrorMessage = "Comentariul poate avea cel mult 1000 de caractere.")]
    public string? Comentariu { get; set; }
}

public class EvaluareRaspuns
{
    public int Nota { get; set; }

    // XP-ul primit pentru evaluare (BONUS_FEEDBACK, E10)
    public int Xp { get; set; }
}
