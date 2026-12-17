using GreenLoot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GreenLoot.Application.Tests.Persistence;

// The administrator's permission to publish an action without moderation (ProfilCoordonator.PoatePublicaDirect),
// as the database mapping keeps it, asserted like in ModelEfTests on the EF model built in memory. The column
// is what the rule of ActiuniCoordonatorService reads next to the rank: it exists, is never null and is false
// until the administrator grants it.
public class PublicareDirectaModelEfTests
{
    private static IEntityType Entitate<T>() =>
        ModelulEf.Model.FindEntityType(typeof(T))
            ?? throw new InvalidOperationException($"{typeof(T).Name} is not in the model.");

    private static IProperty Proprietate<T>(string nume) =>
        Entitate<T>().FindProperty(nume) ?? throw new InvalidOperationException($"{typeof(T).Name}.{nume} is not mapped.");

    // the physical column name of a property in the table of its entity (the model uses no schema)
    private static string Coloana<T>(string nume)
    {
        var tabel = Entitate<T>().GetTableName()
            ?? throw new InvalidOperationException($"{typeof(T).Name} is not mapped to a table.");
        return Proprietate<T>(nume).GetColumnName(StoreObjectIdentifier.Table(tabel))
            ?? throw new InvalidOperationException($"{typeof(T).Name}.{nume} has no column.");
    }

    // ---------- the administrator's permission ----------

    [Fact]
    public void PermisiuneaDeAPublicaDirect_EsteOColoanaNotNull_CuImplicitFalse()
    {
        // without the permission, which is the default, an action goes to moderation: the column can never be null
        var permisiune = Proprietate<ProfilCoordonator>(nameof(ProfilCoordonator.PoatePublicaDirect));

        Assert.Equal("poate_publica_direct", Coloana<ProfilCoordonator>(nameof(ProfilCoordonator.PoatePublicaDirect)));
        Assert.False(permisiune.IsNullable);
        Assert.Equal(false, permisiune.GetDefaultValue());
    }
}
