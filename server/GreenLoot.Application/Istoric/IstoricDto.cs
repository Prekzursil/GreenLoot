namespace GreenLoot.Application.Istoric;

// GET /api/eu/istoric (CF-V17): participările validate, calculate din înscrieri și din registrul de puncte
public class IstoricDto
{
    public int NrParticipari { get; set; }
    public decimal OreTotal { get; set; }
    public int XpTotal { get; set; }
    public List<ParticipareIstoricDto> Participari { get; set; } = new();
}

public class ParticipareIstoricDto
{
    public Guid ActiuneId { get; set; }
    public string Slug { get; set; } = "";
    public string Titlu { get; set; } = "";
    public string Oras { get; set; } = "";
    public string Organizatie { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public decimal Ore { get; set; }
    public int Xp { get; set; }
    public int Frunze { get; set; }

    // XP-ul pe motive: participare, bonusuri, boost, evaluare
    public List<XpPeMotivDto> Detalii { get; set; } = new();

    // nota dată la evaluare (CF-V21), dacă există
    public int? Nota { get; set; }
}

public class XpPeMotivDto
{
    public string Motiv { get; set; } = "";
    public string Eticheta { get; set; } = "";
    public int Xp { get; set; }
}

// GET /api/eu/boost (CF-C12): boost-urile nefolosite, nerevocate și neexpirate (v_boost_disponibil)
public class BoostDto
{
    public int Procent { get; set; }
    public DateTime AcordataLa { get; set; }
    public DateTime ExpiraLa { get; set; }
    public string Actiune { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Mesaj { get; set; }
}
