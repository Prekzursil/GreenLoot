namespace GreenLoot.Application.Actiuni;

public class ActiuniFiltru
{
    public int? RegiuneId { get; set; }
    public int? OrasId { get; set; }
    public DateOnly? DataDe { get; set; }
    public DateOnly? DataPana { get; set; }
    public int Pagina { get; set; } = 1;
    public int DimensiunePagina { get; set; } = 6;
}

public class PaginaRezultate<T>
{
    public List<T> Elemente { get; set; } = new();
    public int Total { get; set; }
    public int Pagina { get; set; }
    public int DimensiunePagina { get; set; }
}

public class ActiuneSumarDto
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string Titlu { get; set; } = "";
    public int OrasId { get; set; }
    public string Oras { get; set; } = "";
    public int RegiuneId { get; set; }
    public string Regiune { get; set; } = "";
    public DateTime Inceput { get; set; }
    public DateTime Sfarsit { get; set; }
    public int NrLocuri { get; set; }
    public int LocuriLibere { get; set; }
    public List<string> Materiale { get; set; } = new();
    public string Organizatie { get; set; } = "";
}

public class ActiuneDetaliiDto : ActiuneSumarDto
{
    public string? Descriere { get; set; }
    public string? Instructiuni { get; set; }
    public string? Echipament { get; set; }
    public string? Tinuta { get; set; }
    public decimal? Lat { get; set; }   // ⚠️ VERIFICĂ: dacă în Actiune.cs e double, schimbă aici în double?
    public decimal? Lng { get; set; }

    // "INSCRIS", "RETRAS" sau null; se completează doar pentru un voluntar logat
    public string? StatusInscriereMea { get; set; }
}