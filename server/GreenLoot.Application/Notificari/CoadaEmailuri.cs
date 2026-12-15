namespace GreenLoot.Application.Notificari;

// e-mailul care însoțește o notificare; adresa și numele se iau la trimitere, din contul utilizatorului
public record EmailNotificare(Guid UtilizatorId, string Tip, string Mesaj, string? Link);

// Coada e trimisă în fundal (Infrastructure), ca o cerere să nu aștepte serverul de e-mail
// și ca un server de e-mail căzut să nu blocheze moderarea sau jobul.
public interface ICoadaEmailuri
{
    void Pune(EmailNotificare email);
}
