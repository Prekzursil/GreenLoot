namespace GreenLoot.Application.Progres;

// Răspunsul GET /api/eu/progres. Forma urmează ProgresVoluntar din client
// (client/src/app/core/models/progres.ts), plus câmpurile pentru nivel.
public class ProgresDto
{
    public string Nume { get; set; } = "";

    public int Nivel { get; set; }
    public string NumeNivel { get; set; } = "";
    public int Xp { get; set; }
    public int XpNivelCurent { get; set; }      // pragul nivelului actual
    public int? XpNivelUrmator { get; set; }    // pragul următor; null la nivelul maxim

    public int Frunze { get; set; }

    // o sticlă = o Frunză (⌊XP / 10⌋ pe participare); containerul se golește la capacitate
    public int SticleTotal { get; set; }
    public int SticleInContainer { get; set; }
    public int Capacitate { get; set; }
    public int GolitDe { get; set; }

    public int SerieLuni { get; set; }
    public decimal Fiabilitate { get; set; }    // R între 0 și 1 (raport, 3.5.7)

    public List<SticlePrimite> UltimeleSticle { get; set; } = new();
    // numele insignelor obținute (lista completă, cu cele neobținute: GET /api/eu/insigne)
    public List<string> Insigne { get; set; } = new();
}

public class SticlePrimite
{
    public string Actiune { get; set; } = "";
    public DateTime Data { get; set; }
    public int Sticle { get; set; }
}

// Răspunsul GET /api/eu/insigne: o insignă din catalog, cu starea ei pentru voluntarul logat.
public class InsignaDto
{
    public string Cod { get; set; } = "";
    public string Nume { get; set; } = "";
    public string Descriere { get; set; } = "";   // condiția de obținere (raport, 3.5.6)
    public string Element { get; set; } = "";     // elementul vizual (insigna.element_copac)
    public bool Obtinuta { get; set; }
    public DateTime? ObtinutaLa { get; set; }
}
