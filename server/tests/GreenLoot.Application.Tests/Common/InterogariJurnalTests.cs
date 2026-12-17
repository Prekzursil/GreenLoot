using GreenLoot.Application.Common;
using GreenLoot.Domain.Audit;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Tests.Common;

// The choices over the audit journal (InterogariJurnal) as pure functions: at an action that was rejected and then
// retracted by an administrator the coordinator sees the reason of the later decision, whichever it was, and at
// the same date the entry written later (the higher id) wins. The administrator's retraction is an operation of its
// own (RETRAGERE_ACTIUNE_ADMIN): the volunteer's withdrawal (RETRAGERE_ACTIUNE, details "tarzie") is another event
// and is not among the decisions whose reason is read. An action is "published directly" only while the newest of
// its publication and approval entries is the publication. The query behind them is checked on the SQL it
// produces; no connection is opened.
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

    // the operation does not matter to the reasons read below, so by default the entry has one of its own
    private static IntrareJurnal Intrare(
        long id, DateTime la, string detalii, string entitate = Id, string operatie = "O_ALTA_OPERATIE") =>
        new(id, entitate, operatie, detalii, la);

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

    // ---------- published directly: the newest of publication and approval decides ----------

    private const string Publicata = "{\"rang\":\"PAZITOR\",\"demo\":true}";
    private const string FaraDetalii = "{}";
    private static readonly DateTime LaPublicare = new(2026, 12, 10, 12, 0, 0);
    private static readonly DateTime LaAprobare = new(2026, 12, 17, 9, 30, 0);

    private static IntrareJurnal Publicare(long id = 1, DateTime? la = null, string entitate = Id) =>
        Intrare(id, la ?? LaPublicare, Publicata, entitate, OperatiiAudit.PublicareDirectaActiune);

    private static IntrareJurnal Aprobare(long id = 2, DateTime? la = null, string entitate = Id) =>
        Intrare(id, la ?? LaAprobare, FaraDetalii, entitate, OperatiiAudit.AprobareActiune);

    [Fact]
    public void DoarPublicareaDirecta_ActiuneaEPublicataDirect()
    {
        var publicata = Assert.Single(InterogariJurnal.PublicarileDirecte([Publicare()]));

        Assert.Equal(Id, publicata.Key);
        Assert.Equal(LaPublicare, publicata.Value);     // the date of the publication entry
    }

    [Fact]
    public void PublicareaApoiAprobarea_ActiuneaNuMaiEPublicataDirect()
    {
        // published directly, then retracted, corrected and approved through moderation: the publication entry
        // stays in the journal, but the later approval decides
        Assert.Empty(InterogariJurnal.PublicarileDirecte([Publicare(), Aprobare()]));
    }

    [Fact]
    public void AprobareaApoiPublicarea_ActiuneaEPublicataDirect()
    {
        var publicata = Assert.Single(InterogariJurnal.PublicarileDirecte(
            [Aprobare(id: 1, la: LaPublicare), Publicare(id: 2, la: LaAprobare)]));

        Assert.Equal(LaAprobare, publicata.Value);
    }

    [Fact]
    public void DoarAprobarea_ActiuneaNuEPublicataDirect()
    {
        Assert.Empty(InterogariJurnal.PublicarileDirecte([Aprobare()]));
    }

    [Fact]
    public void PublicareaSiAprobareaLAceasiData_CeaScrisaMaiTarziuCastiga()
    {
        // the approval written later (the higher id) hides the publication; written earlier, it does not
        Assert.Empty(InterogariJurnal.PublicarileDirecte([Publicare(id: 1), Aprobare(id: 2, la: LaPublicare)]));
        Assert.Equal(LaPublicare, Assert.Single(InterogariJurnal.PublicarileDirecte(
            [Aprobare(id: 1, la: LaPublicare), Publicare(id: 2)])).Value);
    }

    [Fact]
    public void AlteIntrariAleActiunii_NuSchimbaDecizia()
    {
        // a rejection or an administrator's retraction, later than the publication, is not an approval
        var publicata = Assert.Single(InterogariJurnal.PublicarileDirecte(
        [
            Publicare(),
            Intrare(2, LaAprobare, Respinsa, Id, OperatiiAudit.RespingereActiune),
            Intrare(3, LaAprobare, Retrasa, Id, OperatiiAudit.RetragereActiuneAdmin),
            Intrare(4, LaAprobare, RetragereaVoluntarului, Id, OperatiiAudit.RetragereActiune),
        ]));

        Assert.Equal(LaPublicare, publicata.Value);
    }

    [Fact]
    public void FiecareActiuneEDecisaSingura()
    {
        var publicate = InterogariJurnal.PublicarileDirecte(
        [
            Publicare(),
            Publicare(id: 5, entitate: AltId), Aprobare(id: 6, entitate: AltId),
        ]);

        Assert.Equal(LaPublicare, Assert.Single(publicate).Value);     // the first action only
    }

    [Fact]
    public void FaraIntrari_NuExistaNicioPublicareDirecta()
    {
        Assert.Empty(InterogariJurnal.PublicarileDirecte([]));
    }

    [Fact]
    public void AprobarileActiunii_PublicareaDirectaSiAprobareaPrinModerare()
    {
        Assert.Equal(
            new[] { OperatiiAudit.PublicareDirectaActiune, OperatiiAudit.AprobareActiune },
            InterogariJurnal.AprobariAleActiunii);
        Assert.DoesNotContain(OperatiiAudit.RespingereActiune, InterogariJurnal.AprobariAleActiunii);
        Assert.DoesNotContain(OperatiiAudit.RetragereActiuneAdmin, InterogariJurnal.AprobariAleActiunii);
        Assert.DoesNotContain(OperatiiAudit.RetragereActiune, InterogariJurnal.AprobariAleActiunii);
    }

    // ---------- the query ----------

    [Fact]
    public void Intrarile_SeTraducPeJurnalulDeAudit_CuOperatiileSiEntitatileDinListe()
    {
        using var db = ContextFaraConexiune();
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

    [Fact]
    public void PublicareaSiAprobarea_SeCitescDinJurnalulDeAudit_FiecareOData()
    {
        // the rows PublicarileDirecte decides on: only the publication and the approval of the actions asked for
        using var db = ContextFaraConexiune();
        var sql = db.Intrarile([.. InterogariJurnal.AprobariAleActiunii, .. InterogariJurnal.AprobariAleActiunii], [Id, Id])
            .Select(j => new { j.Id, j.EntitateId, j.Operatie, j.La })
            .ToQueryString()
            .ToUpperInvariant();

        Assert.Contains("JURNAL_AUDIT", sql, Text);
        Assert.Equal(1, DeCateOri(sql, "PUBLICARE_DIRECTA_ACTIUNE"));
        Assert.Equal(1, DeCateOri(sql, "APROBARE_ACTIUNE"));
        Assert.Equal(1, DeCateOri(sql, Id.ToUpperInvariant()));
        Assert.DoesNotContain("RESPINGERE", sql, Text);
    }

    // a context that opens no connection: only the SQL of a query is read from it
    private static GreenLootDbContext ContextFaraConexiune() => new(new DbContextOptionsBuilder<GreenLootDbContext>()
        .UseMySql("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza", new MySqlServerVersion(new Version(8, 4, 0)))
        .UseSnakeCaseNamingConvention()
        .Options);

    private static int DeCateOri(string text, string parte) => text.Split(parte).Length - 1;
}
