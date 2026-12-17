using System.Security.Cryptography;

namespace GreenLoot.Application.AdminConturi;

// Parola temporară pe care administratorul o dă unui cont: la resetarea parolei și la crearea unui administrator.
// Sunt 20 de caractere dintr-un alfabet fără semnele care se confundă la citit (0 O 1 l I), în patru grupe de
// câte cinci, despărțite prin cratimă, cu cel puțin o literă mare, una mică și o cifră. Respectă regulile de
// parolă cu care e configurat Identity (AddInfrastructure): are 23 de caractere (minim 8), iar cratimele sunt
// caracterul care nu e literă nici cifră. Nu se scrie niciodată în jurnal, în notificări sau în loguri.
public static class ParolaTemporara
{
    public const int Grupe = 4;
    public const int CaracterePerGrupa = 5;
    public const char Despartitor = '-';

    // 57 de semne: literele mari fără O și I, cele mici fără l, cifrele fără 0 și 1
    public const string Alfabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    public static string Genereaza()
    {
        while (true)
        {
            var grupe = Enumerable.Range(0, Grupe)
                .Select(_ => RandomNumberGenerator.GetString(Alfabet, CaracterePerGrupa))
                .ToArray();

            // o valoare fără unul dintre cele trei feluri de semne se aruncă întreagă și se trag alte 20
            if (AreToateFelurile(grupe))
            {
                return string.Join(Despartitor, grupe);
            }
        }
    }

    private static bool AreToateFelurile(string[] grupe)
    {
        var semne = string.Concat(grupe);

        return semne.Any(char.IsUpper) && semne.Any(char.IsLower) && semne.Any(char.IsDigit);
    }
}
