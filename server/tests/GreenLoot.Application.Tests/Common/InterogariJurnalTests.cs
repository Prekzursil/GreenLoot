using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Tests.Common;

// The choices over the audit journal (InterogariJurnal) as pure functions: at an action that was rejected and then
// retracted by an administrator the coordinator sees the reason of the later decision, whichever it was, and at
// the same date the entry written later (the higher id) wins. The administrator's retraction is an operation of its
// own (RETRAGERE_ACTIUNE_ADMIN): the volunteer's withdrawal (RETRAGERE_ACTIUNE, details "tarzie") is another event
// and is not among the decisions whose reason is read. The query behind them is checked on the SQL it produces;
// no connection is opened.
public class InterogariJurnalTests
{
    private const StringComparison Text = StringComparison.Ordinal;
    private const string Id = "00000000-0000-0000-0000-000000000001";
    private const string AltId = "00000000-0000-0000-0000-000000000002";
    private const string Respinsa = "{\"motiv\":\"Locația nu e precizată\"}";
    private const string Retrasa = "{\"motiv\":\"Acțiunea încalcă regulamentul\",\"inscrieriAnulate\":2,\"publicareDirecta\":true}";
    private const string RetragereaVoluntarului = "{\"tarzie\":false}";

    private static readonly DateTime LaRespingere = new(2026, 12, 10, 12, 0, 0);
    private static readonly DateTime LaRetragere = new(2026, 12, 17, 9, 30, 0);

    private static IntrareJurnal Intrare(long id, DateTime la, string detalii, string entitate = Id) =>
        new(id, entitate, detalii, la);

    // ---------- the reason of the latest decision ----------

    [Fact]
    public void RetragereaDupaRespingere_AduceMotivulRetragerii()
    {
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(1, LaRespingere, Respinsa),
            Intrare(2, LaRetragere, Retrasa),
        ]);

        // "motiv" is read; the other details of the entry are not reasons
        Assert.Equal("Acțiunea încalcă regulamentul", motive[Id]);
    }

    [Fact]
    public void RespingereaDupaRetragere_AduceMotivulRespingerii()
    {
        // the same two dates the other way round: the later decision wins, whichever it is
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(1, LaRetragere, Retrasa),
            Intrare(2, LaRetragere.AddDays(1), Respinsa),
        ]);

        Assert.Equal("Locația nu e precizată", motive[Id]);
    }

    [Fact]
    public void OrdineaDinLista_NuConteaza()
    {
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(2, LaRetragere, Retrasa),
            Intrare(1, LaRespingere, Respinsa),
        ]);

        Assert.Equal("Acțiunea încalcă regulamentul", motive[Id]);
    }

    [Fact]
    public void LaAceeasiData_CeaScrisaMaiTarziuCastiga()
    {
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(9, LaRetragere, Respinsa),
            Intrare(5, LaRetragere, Retrasa),
        ]);

        Assert.Equal("Locația nu e precizată", motive[Id]);
    }

    [Fact]
    public void CeaMaiNouaIntrareFaraMotiv_NuDaNiciunMotiv()
    {
        // only the newest entry counts: when it carries no reason (as the volunteer's withdrawal, "tarzie"),
        // an older entry with a reason does not take its place
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(1, LaRespingere, Respinsa),
            Intrare(2, LaRetragere, RetragereaVoluntarului),
        ]);

        Assert.Empty(motive);
    }

    [Fact]
    public void FiecareEntitateAreMotivulEi()
    {
        var motive = InterogariJurnal.MotiveleCeleMaiNoi(
        [
            Intrare(1, LaRespingere, Respinsa),
            Intrare(2, LaRetragere, Retrasa),
            Intrare(3, LaRetragere, RetragereaVoluntarului, AltId),     // this entity: no reason at its newest entry
        ]);

        Assert.Equal("Acțiunea încalcă regulamentul", Assert.Single(motive).Value);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"tarzie\":true}")]
    [InlineData("{\"motiv\":7}")]
    [InlineData("{nu e json")]
    public void DetaliileFaraMotiv_SuntLasateDeoparte(string detalii)
    {
        Assert.Empty(InterogariJurnal.MotiveleCeleMaiNoi([Intrare(1, LaRespingere, detalii)]));
    }

    [Fact]
    public void FaraIntrari_NuExistaNiciunMotiv()
    {
        Assert.Empty(InterogariJurnal.MotiveleCeleMaiNoi([]));
    }

    // ---------- the date of the latest entry ----------

    [Fact]
    public void CeaMaiNoua_EsteCeaCuDataCeaMaiMare_NuCeaCuIdulCelMare()
    {
        // first in the list and with the higher id, but written earlier: the date decides
        var ceaMaiNoua = Assert.Single(InterogariJurnal.CeleMaiNoi(
        [
            Intrare(10, LaRespingere, Respinsa),
            Intrare(2, LaRetragere, Retrasa),
        ]));

        Assert.Equal(2, ceaMaiNoua.Id);
    }

    [Fact]
    public void CeaMaiNoua_LaAceeasiData_EsteCeaCuIdulCelMare()
    {
        var celeMaiNoi = InterogariJurnal.CeleMaiNoi(
        [
            Intrare(4, LaRetragere, Respinsa),
            Intrare(7, LaRetragere, Retrasa),
            Intrare(1, LaRetragere, Retrasa, AltId),
        ]);

        Assert.Equal(new long[] { 1, 7 }, celeMaiNoi.Select(i => i.Id).Order().ToArray());
    }

    // ---------- the administrator's retraction is an operation of its own ----------

    [Fact]
    public void RetragereaAdministratorului_AltNumeDeOperatieDecatRetragereaVoluntarului()
    {
        Assert.Equal("RETRAGERE_ACTIUNE", OperatiiAudit.RetragereActiune);                // the volunteer's withdrawal
        Assert.Equal("RETRAGERE_ACTIUNE_ADMIN", OperatiiAudit.RetragereActiuneAdmin);
    }

    [Fact]
    public void DeciziileAsupraActiunii_RespingereaSiRetragereaAdministratorului_FaraRetragereaVoluntarului()
    {
        Assert.Equal(
            new[] { OperatiiAudit.RespingereActiune, OperatiiAudit.RetragereActiuneAdmin },
            InterogariJurnal.DeciziiAsupraActiunii);
        Assert.DoesNotContain(OperatiiAudit.RetragereActiune, InterogariJurnal.DeciziiAsupraActiunii);
    }

    // ---------- the query ----------

    [Fact]
    public void Intrarile_SeTraducPeJurnalulDeAudit_CuOperatiileSiEntitatileDinListe()
    {
        var optiuni = new DbContextOptionsBuilder<GreenLootDbContext>()
            .UseMySql("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza", new MySqlServerVersion(new Version(8, 4, 0)))
            .UseSnakeCaseNamingConvention()
            .Options;

        using var db = new GreenLootDbContext(optiuni);
        var sql = db.Intrarile(
                [.. InterogariJurnal.DeciziiAsupraActiunii, .. InterogariJurnal.DeciziiAsupraActiunii],
                [Id, AltId, Id])
            .Select(j => new { j.Id, j.EntitateId, j.Detalii, j.La })
            .ToQueryString()
            .ToUpperInvariant();

        Assert.Contains("JURNAL_AUDIT", sql, Text);
        // each operation and each entity once: the lists are deduplicated before they reach the query
        Assert.Equal(1, DeCateOri(sql, "RESPINGERE_ACTIUNE"));
        Assert.Equal(1, DeCateOri(sql, "RETRAGERE_ACTIUNE_ADMIN"));
        // the administrator's retraction is the only "RETRAGERE_ACTIUNE" of the query: the volunteer's is not asked for
        Assert.Equal(1, DeCateOri(sql, "RETRAGERE_ACTIUNE"));
        Assert.Equal(1, DeCateOri(sql, Id.ToUpperInvariant()));
        Assert.Equal(1, DeCateOri(sql, AltId.ToUpperInvariant()));
    }

    private static int DeCateOri(string text, string parte) => text.Split(parte).Length - 1;
}
