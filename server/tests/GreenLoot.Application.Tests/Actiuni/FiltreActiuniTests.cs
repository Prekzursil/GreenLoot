using System.ComponentModel.DataAnnotations;
using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Tests.Actiuni;

// The two filters the public action list was missing (CF-V02): the collected material and "free spots only".
// The range of the material id is a data annotation on the filter (checked here through Validator, like
// DtoValidareTests; a value of 0 or less is refused by the API with 400 and the Romanian message). What the
// filters select from the database needs MySQL and stays with the API suites.
public class FiltreActiuniTests
{
    private static List<ValidationResult> Erori(object filtru)
    {
        var rezultat = new List<ValidationResult>();
        Validator.TryValidateObject(filtru, new ValidationContext(filtru), rezultat, validateAllProperties: true);
        return rezultat;
    }

    private static string[] CampuriCuErori(object filtru) =>
        [.. Erori(filtru).SelectMany(r => r.MemberNames).Distinct().Order(StringComparer.Ordinal)];

    [Fact]
    public void FiltrulFaraNimicAles_NuCereMaterialNiciLocuriLibere()
    {
        var filtru = new ActiuniFiltru();

        Assert.Null(filtru.Material);
        Assert.False(filtru.DoarLocuriLibere);
        Assert.Empty(CampuriCuErori(filtru));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Materialul_PrimesteOriceIdPozitiv(int id)
    {
        // whether the id exists is not checked: an unknown one gives an empty list, like an unknown region
        var filtru = new ActiuniFiltru { Material = id, DoarLocuriLibere = true };

        Assert.Empty(CampuriCuErori(filtru));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Materialul_RefuzaIdulZeroSauNegativ_CuMesajInRomana(int id)
    {
        var filtru = new ActiuniFiltru { Material = id };

        Assert.Equal(["Material"], CampuriCuErori(filtru));
        Assert.Equal("Materialul ales nu este valid.", Assert.Single(Erori(filtru)).ErrorMessage);
    }
}
