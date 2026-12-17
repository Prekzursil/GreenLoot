using System.ComponentModel.DataAnnotations;
using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Anunturi;
using GreenLoot.Application.Auth;
using GreenLoot.Application.CereriCoordonator;
using GreenLoot.Application.ContulMeu;
using GreenLoot.Application.Evaluari;
using GreenLoot.Application.Moderare;
using GreenLoot.Application.PanouCoordonator;
using GreenLoot.Application.Validare;

namespace GreenLoot.Application.Tests.Validari;

// The validation rules the request models declare with data annotations: the rules ASP.NET Core applies
// before a controller action runs ([ApiController] answers 400 with the error messages).
// They are checked through System.ComponentModel.DataAnnotations.Validator, without an HTTP host.
// Rules that need the database (whether a city or a material exists, uniqueness of the e-mail) are not here;
// they stay with the tests/*.mjs API suites.
public class DtoValidareTests
{
    // the properties a request is rejected on, in alphabetical order
    private static string[] CampuriCuErori(object cerere)
    {
        var rezultat = new List<ValidationResult>();
        Validator.TryValidateObject(cerere, new ValidationContext(cerere), rezultat, validateAllProperties: true);
        return [.. rezultat.SelectMany(r => r.MemberNames).Distinct().Order(StringComparer.Ordinal)];
    }

    private static void Valid(object cerere) => Assert.Empty(CampuriCuErori(cerere));

    private static void RefuzataPe(object cerere, params string[] campuri) => Assert.Equal(campuri, CampuriCuErori(cerere));

    private static InregistrareRequest InregistrareValida() => new()
    {
        Nume = "Popescu", Prenume = "Ana", Email = "ana@example.test", Parola = "Parola123!", OrasId = 1
    };

    // ---------- Registration and login (scenario 1) ----------

    [Fact]
    public void Inregistrarea_DateComplete_EsteValida() => Valid(InregistrareValida());

    [Fact]
    public void Inregistrarea_NumeleSiPrenumele_SuntObligatorii_SiDeCelMult60DeCaractere()
    {
        var cerere = InregistrareValida();
        cerere.Nume = "";
        RefuzataPe(cerere, "Nume");

        cerere = InregistrareValida();
        cerere.Prenume = new string('a', 61);
        RefuzataPe(cerere, "Prenume");

        cerere = InregistrareValida();
        cerere.Nume = new string('a', 60);
        cerere.Prenume = new string('b', 60);
        Valid(cerere);
    }

    [Fact]
    public void Inregistrarea_Emailul_EsteObligatoriuValid_SiDeCelMult256DeCaractere()
    {
        var cerere = InregistrareValida();
        cerere.Email = "";
        RefuzataPe(cerere, "Email");

        cerere = InregistrareValida();
        cerere.Email = "ana";
        RefuzataPe(cerere, "Email");

        cerere = InregistrareValida();
        cerere.Email = new string('a', 252) + "@example.test"; // 266 characters
        RefuzataPe(cerere, "Email");
    }

    [Fact]
    public void Inregistrarea_ParolaEsteObligatoare_IarOrasulTrebuieAles()
    {
        // The strength of the password is checked by Identity when the account is created, not here
        // (see EroriIdentityRoTests for the rules Identity is configured with).
        var cerere = InregistrareValida();
        cerere.Parola = "";
        RefuzataPe(cerere, "Parola");

        cerere = InregistrareValida();
        cerere.OrasId = 0;
        RefuzataPe(cerere, "OrasId");
    }

    [Fact]
    public void Autentificarea_CereUnEmailValidSiParola()
    {
        Valid(new AutentificareRequest { Email = "ana@example.test", Parola = "Parola123!" });

        RefuzataPe(new AutentificareRequest { Email = "", Parola = "x" }, "Email");
        RefuzataPe(new AutentificareRequest { Email = "ana", Parola = "x" }, "Email");
        RefuzataPe(new AutentificareRequest { Email = "ana@example.test", Parola = "" }, "Parola");
    }

    [Fact]
    public void Autentificarea_AreOLimitaPentruEmail_NuSiPentruParola()
    {
        // the e-mail column holds 256 characters, so no account can have a longer one; the password has
        // no cap on purpose (see AutentificareRequest): a limit added here would lock out accounts whose
        // passwords are longer
        RefuzataPe(new AutentificareRequest { Email = new string('a', 257), Parola = "x" }, "Email");
        Valid(new AutentificareRequest { Email = "ana@example.test", Parola = "P1!" + new string('a', 5000) });
    }

    [Fact]
    public void Autentificarea_AcceptaUnEmailExactDe256DeCaractere()
    {
        // the limit is the length of the column: 256 is accepted, 257 is refused (R-21)
        Valid(new AutentificareRequest { Email = new string('a', 243) + "@example.test", Parola = "x" });
    }

    // SEC-14: a password that is set (registration, coordinator request, change) is at most 128 characters
    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void ParolaCareSeStabileste_AreCelMult128DeCaractere(int lungime, bool acceptata)
    {
        var parola = "P1!" + new string('a', lungime - 3);

        var inregistrare = InregistrareValida();
        inregistrare.Parola = parola;
        Assert.Equal(acceptata, !CampuriCuErori(inregistrare).Contains("Parola"));

        var coordonator = new CerereCoordonatorRequest
        {
            Nume = "Ionescu", Prenume = "Mihai", Email = "mihai@example.test", Parola = parola,
            OrasId = 1, InstitutieId = 1
        };
        Assert.Equal(acceptata, !CampuriCuErori(coordonator).Contains("Parola"));

        var campuri = CampuriCuErori(new SchimbareParolaRequest { ParolaCurenta = parola, ParolaNoua = parola });
        Assert.Equal(acceptata, !campuri.Contains("ParolaCurenta"));
        Assert.Equal(acceptata, !campuri.Contains("ParolaNoua"));
    }

    [Fact]
    public void CerereaDeCoordonator_AceleasiReguliCaInregistrarea_PlusInstitutia()
    {
        // "aceleași reguli ca la înregistrare" (ContulMeu): the same name, e-mail, password and city rules
        var cerere = new CerereCoordonatorRequest
        {
            Nume = "Ionescu", Prenume = "Mihai", Email = "mihai@example.test", Parola = "Parola123!",
            OrasId = 1, InstitutieId = 1
        };
        Valid(cerere);

        cerere.Nume = "";
        cerere.Email = "mihai";
        RefuzataPe(cerere, "Email", "Nume");

        cerere = new CerereCoordonatorRequest
        {
            Nume = "Ionescu", Prenume = "Mihai", Email = "mihai@example.test", Parola = "Parola123!", OrasId = 1
        };
        RefuzataPe(cerere, "InstitutieId");

        cerere.InstitutieId = 1;
        cerere.OrasId = 0;
        RefuzataPe(cerere, "OrasId");
    }

    // ---------- My account (W13) ----------

    [Fact]
    public void ModificareaContului_CereNumelePrenumeleSiOrasul()
    {
        Valid(new ModificareContRequest { Nume = "Popescu", Prenume = "Ana", OrasId = 1 });

        RefuzataPe(new ModificareContRequest { Nume = "", Prenume = "Ana", OrasId = 1 }, "Nume");
        RefuzataPe(new ModificareContRequest { Nume = "Popescu", Prenume = "", OrasId = 1 }, "Prenume");
        RefuzataPe(new ModificareContRequest { Nume = new string('a', 61), Prenume = "Ana", OrasId = 1 }, "Nume");
        RefuzataPe(new ModificareContRequest { Nume = "Popescu", Prenume = "Ana", OrasId = 0 }, "OrasId");
    }

    [Fact]
    public void SchimbareaParolei_CereParolaCurentaSiParolaNoua()
    {
        Valid(new SchimbareParolaRequest { ParolaCurenta = "Vechea123!", ParolaNoua = "Noua123!" });

        RefuzataPe(new SchimbareParolaRequest { ParolaCurenta = "", ParolaNoua = "Noua123!" }, "ParolaCurenta");
        RefuzataPe(new SchimbareParolaRequest { ParolaCurenta = "Vechea123!", ParolaNoua = "" }, "ParolaNoua");
    }

    // ---------- Feedback (scenario 10, CF-V21) ----------

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(5, true)]  // "Alege o nota (1-5)"
    [InlineData(0, false)]
    [InlineData(6, false)]
    [InlineData(-1, false)]
    public void Evaluarea_PrinsteDoarNoteIntre1Si5(int nota, bool valida)
    {
        var cerere = new EvaluareRequest { Nota = nota };

        if (valida) Valid(cerere);
        else RefuzataPe(cerere, "Nota");
    }

    [Fact]
    public void Evaluarea_ComentariulEFacultativ_SiDeCelMult1000DeCaractere()
    {
        // the limit is the one of the column feedback.comentariu (checked in ModelEfTests); no document fixes it
        Valid(new EvaluareRequest { Nota = 5 });
        Valid(new EvaluareRequest { Nota = 5, Comentariu = new string('a', 1000) });

        RefuzataPe(new EvaluareRequest { Nota = 5, Comentariu = new string('a', 1001) }, "Comentariu");
    }

    // ---------- Moderation and cancellation (scenarios 3 and 5) ----------

    [Fact]
    public void Respingerea_CereUnMotivDeCelMult500DeCaractere()
    {
        Valid(new RespingereRequest { Motiv = "Locatia nu este precizata." });
        Valid(new RespingereRequest { Motiv = new string('a', 500) });

        RefuzataPe(new RespingereRequest { Motiv = "" }, "Motiv");
        RefuzataPe(new RespingereRequest { Motiv = new string('a', 501) }, "Motiv");
    }

    [Fact]
    public void Anularea_CereUnMotiv()
    {
        // the allowed values (METEO, FORTA_MAJORA, ALTUL) are checked by the service
        Valid(new AnulareRequest { Motiv = "METEO" });

        RefuzataPe(new AnulareRequest { Motiv = "" }, "Motiv");
    }

    // ---------- The validation screen (W09, scenario 7) ----------

    [Fact]
    public void Validarea_ListeleGoaleSuntAcceptate()
    {
        // hours, kilograms and recognitions are checked by the service, with the database
        Valid(new ValidareRequest());
        Valid(new ValidareRequest
        {
            Decizii = [new DecizieInscriere { Prezent = true, Ore = 4m }],
            Cantitati = [new CantitateRequest { MaterialId = 1, Kg = 24m }],
            Recunoasteri = [new RecunoastereRequest()],
        });
    }

    [Fact]
    public void Validarea_OListaLipsaDinJson_EsteRefuzata_NuOEroareDeServer()
    {
        // CR-1.4: "decizii": null used to end in a NullReferenceException (a 500)
        RefuzataPe(new ValidareRequest { Decizii = null! }, "Decizii");
        RefuzataPe(new ValidareRequest { Cantitati = null! }, "Cantitati");
        RefuzataPe(new ValidareRequest { Recunoasteri = null! }, "Recunoasteri");
    }

    // ---------- The announcement of an action (CF-C08) ----------

    [Fact]
    public void Anuntul_MesajulEObligatoriu_SiDeCelMult500DeCaractere()
    {
        // "mesajul anunțului, de 1 până în 500 de caractere"
        Valid(new AnuntRequest { Mesaj = "a" });
        Valid(new AnuntRequest { Mesaj = new string('a', 500) });

        RefuzataPe(new AnuntRequest { Mesaj = "" }, "Mesaj");
        RefuzataPe(new AnuntRequest { Mesaj = "   " }, "Mesaj");
        RefuzataPe(new AnuntRequest { Mesaj = new string('a', 501) }, "Mesaj");
    }

    // ---------- The action form (W08, scenario 2): the limits of SEC-05 ----------
    //
    // ActiuneRequest declares its limits through data annotations: title required and at most 200 characters,
    // the four long texts at most 2000, the number of places between 1 and 10000, at least one material.
    // ModelEfTests checks that the database column can hold what the request accepts.

    private static ActiuneRequest ActiuneValida() => new()
    {
        Titlu = "Ecologizare în Parcul Herăstrău",
        OrasId = 1,
        Descriere = "Curățarea malurilor lacului.",
        Inceput = new DateTime(2027, 1, 10, 9, 0, 0, DateTimeKind.Utc),
        Sfarsit = new DateTime(2027, 1, 10, 13, 0, 0, DateTimeKind.Utc),
        NrLocuri = 20,
        MaterialeIds = [1],
    };

    [Fact]
    public void Actiunea_DateComplete_EsteValida() => Valid(ActiuneValida());

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Actiunea_FaraTitlu_EsteRefuzata(string titlu)
    {
        // "Titlul este obligatoriu."
        var cerere = ActiuneValida();
        cerere.Titlu = titlu;

        RefuzataPe(cerere, "Titlu");
    }

    [Fact]
    public void Actiunea_TitlulAreOLimitaDe200DeCaractere()
    {
        // "Titlul poate avea cel mult 200 de caractere." (SEC-05)
        var cerere = ActiuneValida();
        cerere.Titlu = new string('a', 200);
        Valid(cerere);

        cerere.Titlu = new string('a', 201);
        RefuzataPe(cerere, "Titlu");
    }

    [Fact]
    public void Actiunea_TexteleLungiAuOLimitaDe2000DeCaractere()
    {
        // descriere, echipament, ținută și instrucțiuni (SEC-05: the columns are longtext, so the limit is here)
        var cerere = ActiuneValida();
        cerere.Descriere = new string('a', 2000);
        cerere.Echipament = new string('a', 2000);
        cerere.Tinuta = new string('a', 2000);
        cerere.Instructiuni = new string('a', 2000);
        Valid(cerere);

        (string Camp, Action<ActiuneRequest, string?> Seteaza)[] campuri =
        [
            ("Descriere", (c, v) => c.Descriere = v),
            ("Echipament", (c, v) => c.Echipament = v),
            ("Tinuta", (c, v) => c.Tinuta = v),
            ("Instructiuni", (c, v) => c.Instructiuni = v),
        ];

        foreach (var (camp, seteaza) in campuri)
        {
            var preaLung = ActiuneValida();
            seteaza(preaLung, new string('a', 2001));
            RefuzataPe(preaLung, camp);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]     // "Numărul de locuri trebuie să fie între 1 și 10000."
    [InlineData(10000, true)]
    [InlineData(10001, false)]
    [InlineData(-5, false)]
    public void Actiunea_NumarulDeLocuri_EsteIntre1Si10000(int nrLocuri, bool valid)
    {
        var cerere = ActiuneValida();
        cerere.NrLocuri = nrLocuri;

        if (valid) Valid(cerere);
        else RefuzataPe(cerere, "NrLocuri");
    }

    [Fact]
    public void Actiunea_FaraNiciunMaterial_EsteRefuzata()
    {
        // "Alege cel puțin un material." (CR-5.4 notes the same gap in the client form)
        var cerere = ActiuneValida();
        cerere.MaterialeIds = [];

        RefuzataPe(cerere, "MaterialeIds");
    }

    [Fact]
    public void Actiunea_FaraListaDeMateriale_EsteRefuzata()
    {
        // JSON "materialeIds": null must be a 400, not the NullReferenceException of CR-1.4
        var cerere = ActiuneValida();
        cerere.MaterialeIds = null!;

        RefuzataPe(cerere, "MaterialeIds");
    }

    [Fact]
    public void Actiunea_CuCelPutinUnMaterial_NuAreEroareLaMateriale()
    {
        var cerere = ActiuneValida();
        cerere.MaterialeIds = [1, 3];

        Assert.DoesNotContain(nameof(ActiuneRequest.MaterialeIds), CampuriCuErori(cerere));
    }
}
