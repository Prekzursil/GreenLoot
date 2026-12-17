using System.ComponentModel.DataAnnotations;
using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Evaluari;
using GreenLoot.Application.Tests.Gamificare;
using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Entities.Vederi;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GreenLoot.Application.Tests.Persistence;

// What can be asserted about the database mapping without a connection (CR-6.1): the EF model of
// GreenLootDbContext, built in memory. Two things make the mapping part of the contract:
//   - nine services run raw SQL on physical snake_case names (SELECT ... FOR UPDATE), which EF cannot check;
//   - the check constraints repeat, at the database level, the rules of the design report.
// What the model does not hold (triggers, the SQL of the views, stored procedures, all written in
// migrations) needs MySQL and stays with the tests/*.mjs API suites.
public class ModelEfTests
{
    private static IEntityType Entitate(Type tip) =>
        ModelulEf.Model.FindEntityType(tip) ?? throw new InvalidOperationException($"{tip.Name} is not in the model.");

    private static IEntityType Entitate<T>() => Entitate(typeof(T));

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

    private static string[] Nume(IEnumerable<IProperty> proprietati) => [.. proprietati.Select(p => p.Name)];

    private static void AssertIndexUnic(Type entitate, params string[] proprietati)
    {
        var index = Entitate(entitate).GetIndexes()
            .SingleOrDefault(i => i.Properties.Select(p => p.Name).SequenceEqual(proprietati))
            ?? throw new InvalidOperationException($"{entitate.Name} has no index on ({string.Join(", ", proprietati)}).");

        Assert.True(index.IsUnique, $"The index of {entitate.Name} on ({string.Join(", ", proprietati)}) is not unique.");
    }

    private static ICheckConstraint Check(Type entitate, string nume) =>
        Entitate(entitate).GetCheckConstraints().SingleOrDefault(c => c.Name == nume)
            ?? throw new InvalidOperationException($"{entitate.Name} has no check constraint {nume}.");

    // whitespace-independent form of an SQL expression
    private static string Normalizat(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // the maximum length a request property declares through StringLength or MaxLength
    private static int? LimitaDeLungime(Type tip, string proprietate) =>
        tip.GetProperty(proprietate)!.GetCustomAttributes(inherit: true)
            .Select(a => a switch
            {
                StringLengthAttribute s => (int?)s.MaximumLength,
                MaxLengthAttribute m => m.Length,
                _ => null
            })
            .FirstOrDefault(limita => limita is not null);

    private static string Text(IProperty proprietate, object valoare)
    {
        // a property configured with HasConversion keeps its converter in its type mapping
        var converter = proprietate.GetValueConverter() ?? proprietate.GetRelationalTypeMapping().Converter
            ?? throw new InvalidOperationException($"{proprietate.Name} does not save {valoare} as text.");

        return converter.ConvertToProvider?.Invoke(valoare) as string
            ?? throw new InvalidOperationException($"{proprietate.Name} does not save {valoare} as text.");
    }

    // ---------- Physical names used by the raw SQL of the services ----------

    [Fact]
    public void SqlulBrutFolosesteNumeReale_DeAceaMapeazaModelul()
    {
        // InscrieriService, ValidareService, ModerareService, PanouCoordonatorService, AnunturiService:
        //   SELECT * FROM actiune WHERE id = {id} FOR UPDATE
        // ActualizareStatusuri:
        //   SELECT * FROM actiune WHERE status = {statusText} AND sfarsit <= {sfarsit} FOR UPDATE
        // GamificareService, InscrieriService:   SELECT * FROM profil_voluntar   WHERE utilizator_id = {id} FOR UPDATE
        // CereriCoordonatorService, ModerareService: SELECT * FROM profil_coordonator WHERE utilizator_id = {id} FOR UPDATE
        Assert.Equal("actiune", Entitate<Actiune>().GetTableName());
        Assert.Equal("id", Coloana<Actiune>(nameof(Actiune.Id)));
        Assert.Equal("status", Coloana<Actiune>(nameof(Actiune.Status)));
        Assert.Equal("sfarsit", Coloana<Actiune>(nameof(Actiune.Sfarsit)));

        Assert.Equal("profil_voluntar", Entitate<ProfilVoluntar>().GetTableName());
        Assert.Equal("utilizator_id", Coloana<ProfilVoluntar>(nameof(ProfilVoluntar.UtilizatorId)));

        Assert.Equal("profil_coordonator", Entitate<ProfilCoordonator>().GetTableName());
        Assert.Equal("utilizator_id", Coloana<ProfilCoordonator>(nameof(ProfilCoordonator.UtilizatorId)));
    }

    [Theory]
    [InlineData(typeof(Inscriere), "inscriere")]
    [InlineData(typeof(Cantitate), "cantitate")]
    [InlineData(typeof(TranzactiePuncte), "tranzactie_puncte")]
    [InlineData(typeof(JurnalAudit), "jurnal_audit")]
    [InlineData(typeof(Feedback), "feedback")]
    [InlineData(typeof(Recunoastere), "recunoastere")]
    [InlineData(typeof(FolosireBoost), "folosire_boost")]
    [InlineData(typeof(ApplicationUser), "utilizator")]
    public void Tabelele_AuNumeleDinRaport(Type entitate, string tabel)
    {
        Assert.Equal(tabel, Entitate(entitate).GetTableName());
        Assert.True(Entitate(entitate).FindPrimaryKey() is not null, $"{tabel} is a table, so it must have a key");
    }

    [Fact]
    public void StatusurileSeSalveazaCaText_CuNumeleDinEnum()
    {
        // the job compares status = 'DESFASURATA' in raw SQL, and the check constraints list the same names
        Assert.Equal("DESFASURATA", Text(Proprietate<Actiune>(nameof(Actiune.Status)), StatusActiune.DESFASURATA));
        Assert.Equal("VALIDATA", Text(Proprietate<Actiune>(nameof(Actiune.Status)), StatusActiune.VALIDATA));
        Assert.Equal("VALIDAT", Text(Proprietate<Inscriere>(nameof(Inscriere.Status)), StatusInscriere.VALIDAT));
        Assert.Equal("ABSENT", Text(Proprietate<Inscriere>(nameof(Inscriere.Status)), StatusInscriere.ABSENT));
        Assert.Equal("FRUNZE", Text(Proprietate<TranzactiePuncte>(nameof(TranzactiePuncte.Moneda)), MonedaPuncte.FRUNZE));
        Assert.Equal("ANULARE", Text(Proprietate<TranzactiePuncte>(nameof(TranzactiePuncte.Motiv)), MotivTranzactie.ANULARE));
        Assert.Equal("PAZITOR", Text(Proprietate<ScorCoordonator>(nameof(ScorCoordonator.Rang)), RangCoordonator.PAZITOR));
    }

    // ---------- Column sizes against the request limits ----------

    [Fact]
    public void TitlulActiunii_EsteObligatoriu_SiColoanaAreOLungimeMaxima()
    {
        var titlu = Proprietate<Actiune>(nameof(Actiune.Titlu));

        Assert.False(titlu.IsNullable);
        Assert.True(titlu.GetMaxLength() is > 0, "actiune.titlu has no maximum length");
    }

    [Fact]
    public void LungimeaMaximaATitluluiAcceptataDeCerere_NuDepasesteColoana()
    {
        // Otherwise a title the API accepts would be refused by MySQL (a 500 instead of a 400).
        var limitaCerere = LimitaDeLungime(typeof(ActiuneRequest), nameof(ActiuneRequest.Titlu))
            ?? throw new InvalidOperationException("ActiuneRequest.Titlu declares no maximum length (contract of the flows package).");
        var limitaColoana = Proprietate<Actiune>(nameof(Actiune.Titlu)).GetMaxLength();

        Assert.NotNull(limitaColoana);
        Assert.True(limitaCerere <= limitaColoana,
            $"The request accepts titles of {limitaCerere} characters, the column holds {limitaColoana}.");
    }

    [Fact]
    public void NumeleSiPrenumeleUnuiCont_IncapInColoaneleLor()
    {
        // the registration, coordinator and account requests all allow 60 characters
        foreach (var camp in new[] { nameof(ApplicationUser.Nume), nameof(ApplicationUser.Prenume) })
        {
            var limitaCerere = LimitaDeLungime(typeof(InregistrareRequest), camp)
                ?? throw new InvalidOperationException($"InregistrareRequest.{camp} declares no maximum length.");
            var coloana = Proprietate<ApplicationUser>(camp);

            Assert.False(coloana.IsNullable);
            Assert.NotNull(coloana.GetMaxLength());
            Assert.True(limitaCerere <= coloana.GetMaxLength(),
                $"The request accepts {limitaCerere} characters for {camp}, the column holds {coloana.GetMaxLength()}.");
        }
    }

    // ---------- Check constraints (the rules of the report, at database level) ----------

    [Theory]
    [InlineData(typeof(Actiune), "ck_actiune_interval", "sfarsit > inceput")]
    [InlineData(typeof(Actiune), "ck_actiune_locuri", "nr_locuri > 0")]
    [InlineData(typeof(Actiune), "ck_actiune_validata", "status <> 'VALIDATA' OR validata_la IS NOT NULL")]
    [InlineData(typeof(Inscriere), "ck_inscriere_validat", "status <> 'VALIDAT' OR ore_validate IS NOT NULL")]
    [InlineData(typeof(Inscriere), "ck_inscriere_ore", "ore_validate IS NULL OR ore_validate > 0")]
    [InlineData(typeof(Cantitate), "ck_cantitate_kg", "kg >= 0")]
    [InlineData(typeof(Nivel), "ck_nivel_xp", "xp_minim >= 0")]
    [InlineData(typeof(TranzactiePuncte), "ck_tranzactie_moneda", "moneda IN ('XP','FRUNZE')")]
    [InlineData(typeof(TranzactiePuncte), "ck_tranzactie_valoare", "valoare <> 0 AND (valoare > 0 OR motiv = 'ANULARE')")]
    [InlineData(typeof(Feedback), "ck_feedback_nota", "nota BETWEEN 1 AND 5")]
    [InlineData(typeof(Recunoastere), "ck_recunoastere_procent", "procent BETWEEN 1 AND 100")]
    [InlineData(typeof(Recunoastere), "ck_recunoastere_expira", "expira_la > acordata_la")]
    public void RegulileRaportului_SuntCheckConstraintsInBaza(Type entitate, string nume, string regula)
    {
        // e.g. the ledger only accepts negative values for compensations (ANULARE), an absent enrollment
        // cannot be VALIDAT without hours, a feedback grade is between 1 and 5 (CF-V21).
        var check = Check(entitate, nume);

        Assert.Equal(Normalizat(regula), Normalizat(check.Sql));
    }

    // ---------- Keys and unique indexes ----------

    [Fact]
    public void Nivelul_AreCheiaDeclarataDeSeed_SiPragUnic()
    {
        var nivel = Entitate<Nivel>();
        var cheie = nivel.FindPrimaryKey();

        Assert.NotNull(cheie);
        var id = Assert.Single(cheie.Properties);
        Assert.Equal(nameof(Nivel.Id), id.Name);
        Assert.Equal(ValueGenerated.Never, id.ValueGenerated); // the ids 1..5 come from the seed, not from the database
        AssertIndexUnic(typeof(Nivel), nameof(Nivel.XpMinim));
        Assert.Equal("nivel", nivel.GetTableName());
    }

    [Fact]
    public void ParametriiDeGamificare_AuCheiaPeNume_SuntInsamantatiCuValorileDinRaport()
    {
        // The keys Parametri.IncarcaAsync reads (it throws when one is missing) and the values of table 3.5.4.
        var entitate = Entitate<ParametruGamificare>();

        Assert.Equal("parametru_gamificare", entitate.GetTableName());
        Assert.Equal(new[] { nameof(ParametruGamificare.Cheie) }, Nume(entitate.FindPrimaryKey()!.Properties));

        var seed = ModelulEf.Seed<ParametruGamificare>().ToDictionary(p => p.Cheie, p => p.Valoare);

        Assert.Equal(18, seed.Count);
        Assert.Equal(
            ParametriDocumentati.Valori.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToArray(),
            seed.OrderBy(kv => kv.Key, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void OInscriere_EsteUnicaPeVoluntarSiActiune()
    {
        // "un voluntar se înscrie o singură dată la o acțiune" -> 409 "already enrolled"
        AssertIndexUnic(typeof(Inscriere), nameof(Inscriere.ActiuneId), nameof(Inscriere.VoluntarId));

        // (id, voluntar_id) is an alternate key: the target of the composite foreign key of the points ledger
        var cheieAlternativa = Entitate<Inscriere>().GetKeys().Single(k => !k.IsPrimaryKey());
        Assert.Equal(new[] { nameof(Inscriere.Id), nameof(Inscriere.VoluntarId) }, Nume(cheieAlternativa.Properties));
    }

    [Fact]
    public void OTranzactieApartineVoluntaruluiInscrieriiSale()
    {
        // report 6.3: the composite foreign key (inscriere_id, utilizator_id) -> inscriere(id, voluntar_id)
        var cheieStraina = Entitate<TranzactiePuncte>().GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == typeof(Inscriere));

        Assert.Equal(
            new[] { nameof(TranzactiePuncte.InscriereId), nameof(TranzactiePuncte.UtilizatorId) },
            Nume(cheieStraina.Properties));
        Assert.Equal(new[] { nameof(Inscriere.Id), nameof(Inscriere.VoluntarId) }, Nume(cheieStraina.PrincipalKey.Properties));
        Assert.Equal(DeleteBehavior.Restrict, cheieStraina.DeleteBehavior);
    }

    [Fact]
    public void Feedbackul_EsteUnulSingurPeParticipare()
    {
        // scenario 10: "+5 XP, o singură dată pe acțiune"
        AssertIndexUnic(typeof(Feedback), nameof(Feedback.InscriereId));

        // the request and the column agree on the length of the comment (the limit itself is in no document)
        var limitaCerere = LimitaDeLungime(typeof(EvaluareRequest), nameof(EvaluareRequest.Comentariu))
            ?? throw new InvalidOperationException("EvaluareRequest.Comentariu declares no maximum length.");
        Assert.Equal(limitaCerere, Proprietate<Feedback>(nameof(Feedback.Comentariu)).GetMaxLength());
    }

    [Fact]
    public void Recunoasterea_EsteUnaSinguraPeParticipare()
    {
        // a participation gets at most one recognition (the boost). The other rules of scenario 7
        // (at most 3 per action, only for volunteers who were present) are in the service and in a trigger.
        AssertIndexUnic(typeof(Recunoastere), nameof(Recunoastere.InscriereId));
    }

    [Fact]
    public void UnBoostSeFolosesteOdata_IarOParticiparePrimesteUnSingurBoost()
    {
        var folosire = Entitate<FolosireBoost>();

        Assert.Equal(new[] { "RecunoastereId", "VoluntarId" }, Nume(folosire.FindPrimaryKey()!.Properties));
        AssertIndexUnic(typeof(FolosireBoost), "InscriereId");
        AssertIndexUnic(typeof(FolosireBoost), "TranzactieId");
    }

    // ---------- The append-only audit journal ----------

    [Fact]
    public void JurnalulDeAudit_EsteUnTabelCuCheie_NuOEntitateFaraCheie()
    {
        // "Doar de adăugare: trigger-ele refuză UPDATE și DELETE" (CC-S2). The append-only rule itself is
        // enforced by triggers in a migration (MySQL); what holds without a connection is that the journal
        // is an ordinary writable table: a key generated by the database, a table (not a view), never
        // excluded from migrations.
        var jurnal = Entitate<JurnalAudit>();

        // a real table with a key (a key-less type would be read-only or need special handling)
        var cheie = jurnal.FindPrimaryKey();
        Assert.NotNull(cheie);
        var id = Assert.Single(cheie.Properties);
        Assert.Equal(nameof(JurnalAudit.Id), id.Name);
        Assert.Equal(ValueGenerated.OnAdd, id.ValueGenerated);

        Assert.Equal("jurnal_audit", jurnal.GetTableName());
        Assert.Null(jurnal.GetViewName());
        Assert.False(jurnal.IsTableExcludedFromMigrations());
    }

    [Fact]
    public void JurnalulDeAudit_PastreazaOperatiaEntitateaSiDetaliileInJson()
    {
        var entitate = Entitate<JurnalAudit>();

        foreach (var camp in new[] { nameof(JurnalAudit.Operatie), nameof(JurnalAudit.Entitate), nameof(JurnalAudit.EntitateId) })
            Assert.False(Proprietate<JurnalAudit>(camp).IsNullable, camp);

        Assert.Equal(60, Proprietate<JurnalAudit>(nameof(JurnalAudit.Operatie)).GetMaxLength());
        Assert.Equal(64, Proprietate<JurnalAudit>(nameof(JurnalAudit.EntitateId)).GetMaxLength());
        Assert.Equal("json", Proprietate<JurnalAudit>(nameof(JurnalAudit.Detalii)).GetColumnType());
        Assert.Equal("detalii", Coloana<JurnalAudit>(nameof(JurnalAudit.Detalii)));
    }

    // ---------- Views: read only ----------

    [Theory]
    [InlineData(typeof(BoostDisponibil), "v_boost_disponibil")]
    [InlineData(typeof(ScorCoordonator), "v_scor_coordonator")]
    [InlineData(typeof(ClasamentRegiune), "v_clasament_regiuni")]
    public void Viewurile_SuntEntitatiFaraCheie_MapatePeView_NuPeTabele(Type entitate, string view)
    {
        var tip = Entitate(entitate);

        Assert.Null(tip.FindPrimaryKey()); // key-less: nothing can be written to a view
        Assert.Equal(view, tip.GetViewName());
        Assert.Null(tip.GetTableName()); // EF must not try to create a table for a view
    }
}
