using System.Net;
using GreenLoot.Infrastructure.Identity;
using Microsoft.AspNetCore.HttpOverrides;

namespace GreenLoot.Api.Extensions;

// Cheile de configurație ale platformei și valorile lor implicite:
// - Api:Documentatie: pornită implicit doar în Development,
// - Demo:Seed: implicit pornit în Development; în afara Development nu are efect (nu se creează
//   niciodată date demo),
// - Database:MigreazaLaPornire (true) și Https:Redirection (false): aceeași valoare implicită în orice mediu,
// - Proxy:ReteleDeIncredere (nimic) și Proxy:Niveluri (1): pentru rularea în spatele unui reverse proxy,
// - Admin:Email și Admin:Parola (nimic): primul administrator al unei baze de date fără niciunul.
public static class SetariPlatforma
{
    // expunerea documentației API (OpenAPI + Scalar)
    public const string CheieDocumentatie = "Api:Documentatie";

    // aplicarea migrărilor la pornire
    public const string CheieMigrariLaPornire = "Database:MigreazaLaPornire";

    // datele demo (conturile și acțiunile de demonstrație)
    public const string CheieDateDemo = "Demo:Seed";

    // redirecționarea HTTP -> HTTPS (doar când aplicația expune ea însăși HTTPS)
    public const string CheieRedirectionareHttps = "Https:Redirection";

    // rețelele (CIDR) din care poate veni un proxy de încredere, în plus față de loopback
    public const string CheieProxyRetele = "Proxy:ReteleDeIncredere";

    // câți proxy de încredere sunt în fața aplicației: atâtea adrese se iau din X-Forwarded-For
    public const string CheieProxyNiveluri = "Proxy:Niveluri";

    // limita de mărime a corpului unei cereri, în octeți (Kestrel acceptă implicit circa 30 MB)
    public const string CheieLimitaCorpCerere = "Api:LimitaCorpCerereOcteti";

    public const int NiveluriProxyImplicite = 1;

    public const long LimitaCorpCerereImplicita = 1024 * 1024;   // 1 MB

    public static long LimitaCorpCerere(IConfiguration configuratie)
    {
        var limita = configuratie.GetValue(CheieLimitaCorpCerere, LimitaCorpCerereImplicita);

        if (limita <= 0)
        {
            throw new InvalidOperationException(
                $"{CheieLimitaCorpCerere} trebuie să fie un număr pozitiv de octeți (implicit {LimitaCorpCerereImplicita}).");
        }

        return limita;
    }

    public static bool DocumentatieApi(IConfiguration configuratie, IHostEnvironment mediu) =>
        configuratie.GetValue<bool?>(CheieDocumentatie) ?? mediu.IsDevelopment();

    public static bool MigreazaLaPornire(IConfiguration configuratie) =>
        configuratie.GetValue(CheieMigrariLaPornire, true);

    // primul administrator al unei baze de date fără niciunul (ContInitial): adresa și parola din configurație,
    // amândouă sau niciunul. Când e dată numai una, pornirea eșuează cu un mesaj care le numește pe amândouă
    public static (string? Email, string? Parola) AdministratorInitial(IConfiguration configuratie) =>
        ContInitial.Setarile(configuratie[ContInitial.CheieEmail], configuratie[ContInitial.CheieParola]);

    // datele demo se creează numai în Development și numai când Demo:Seed nu e oprit;
    // în orice alt mediu conturile demo nu au ce căuta, deci comutatorul nu se mai citește
    public static bool DateDemo(IConfiguration configuratie, IHostEnvironment mediu) =>
        mediu.IsDevelopment() && configuratie.GetValue(CheieDateDemo, true);

    // avertizează când cineva cere date demo în afara Development, ca cererea să nu treacă neobservată
    public static bool DateDemoCeruteInAfaraDezvoltarii(IConfiguration configuratie, IHostEnvironment mediu) =>
        !mediu.IsDevelopment() && configuratie.GetValue<bool?>(CheieDateDemo) == true;

    public static bool RedirectionareHttps(IConfiguration configuratie) =>
        configuratie.GetValue(CheieRedirectionareHttps, false);

    // antetele X-Forwarded-For și X-Forwarded-Proto se iau în calcul numai când cererea vine de la
    // un proxy de încredere: implicit doar adresele de loopback (nginx din același container);
    // în compose proxy-ul e în rețeaua Docker, care se adaugă prin Proxy:ReteleDeIncredere
    public static ForwardedHeadersOptions AnteteTransmise(IConfiguration configuratie)
    {
        var optiuni = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = Math.Max(NiveluriProxyImplicite, configuratie.GetValue(CheieProxyNiveluri, NiveluriProxyImplicite))
        };

        optiuni.KnownIPNetworks.Clear();
        optiuni.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Loopback, 8));
        optiuni.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.IPv6Loopback, 128));
        optiuni.KnownProxies.Clear();

        // valorile din configurație sunt un text cu rețele separate prin virgulă
        var retele = configuratie[CheieProxyRetele];
        if (string.IsNullOrWhiteSpace(retele))
        {
            return optiuni;
        }

        foreach (var cidr in retele.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            // o valoare greșită se semnalează la pornire, nu se trece peste ea în tăcere
            if (!System.Net.IPNetwork.TryParse(cidr, out var retea))
            {
                throw new InvalidOperationException(
                    $"{CheieProxyRetele} conține o valoare greșită: '{cidr}' (se așteaptă o rețea CIDR, de exemplu 172.16.0.0/12).");
            }

            optiuni.KnownIPNetworks.Add(retea);
        }

        return optiuni;
    }
}
