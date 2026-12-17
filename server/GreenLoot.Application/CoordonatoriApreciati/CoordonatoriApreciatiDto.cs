namespace GreenLoot.Application.CoordonatoriApreciati;

// un coordonator din secțiunea „Coordonatori apreciați în regiunea ta” (W02). Rangul și scorul sunt cele din
// v_scor_coordonator (ultimele 90 de zile); orașul e cel din contul coordonatorului
// Id-ul contului coordonatorului nu face parte din răspuns: e un identificator intern, pe care nici detaliul
// unei acțiuni îl ascunde, iar clientul îl folosea doar pentru urmărirea listei.
public class CoordonatorApreciatDto
{
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Institutie { get; set; } = "";

    // SILVICULTOR sau PAZITOR, cu numele din raport
    public string Rang { get; set; } = "";
    public long Scor { get; set; }
    public string Oras { get; set; } = "";
}
