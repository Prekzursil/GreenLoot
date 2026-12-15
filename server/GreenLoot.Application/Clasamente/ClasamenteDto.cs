namespace GreenLoot.Application.Clasamente;

public class RegiuneClasamentDto
{
    public int RegiuneId { get; set; }
    public string Nume { get; set; } = "";
    public bool EsteRegiuneaMea { get; set; }

    // clasamentul (raport, 3.5.8): ultimele 30 de zile
    public decimal? Scor { get; set; }
    public long Xp30Zile { get; set; }
    public long Voluntari30Zile { get; set; }
    public int Actiuni30Zile { get; set; }

    // butoiul (Figura 4b): ultimele 12 luni, doar acțiunile validate
    public int? ObiectivKgAnual { get; set; }
    public decimal Kg12Luni { get; set; }
    public long Actiuni12Luni { get; set; }
    public long Voluntari12Luni { get; set; }
    public decimal? Procent { get; set; }
}

// liga nivelului (raport, 3.5.8): voluntarii de același nivel, după XP-ul din luna curentă
public class LigaDto
{
    public string Nivel { get; set; } = "";
    public DateTime InceputLuna { get; set; }
    public int NrVoluntari { get; set; }
    public List<LocLigaDto> Primii { get; set; } = new();
    public LocLigaDto Eu { get; set; } = new();
}

// doar inițialele (minimizarea datelor, CT-R1)
public class LocLigaDto
{
    public int Pozitie { get; set; }
    public string Initiale { get; set; } = "";
    public int Xp { get; set; }
    public bool EsteEu { get; set; }
}
