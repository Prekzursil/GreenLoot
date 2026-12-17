using System.Text.RegularExpressions;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Application.Tests.AdminConturi;

// The query behind the administrator's account list (InterogareConturi, used by ConturiService.CautaAsync),
// checked on the SQL it produces: the context is built with the options of the application (as in ModelulEf),
// the query is compiled and rendered with ToQueryString, and no connection is opened. This is what catches a
// construct that does not translate (a LIKE with the wrong arguments, a call EF cannot see into). What the
// query then returns on real data (the search, the order, the page) needs MySQL and stays with admin-conturi.mjs.
public class InterogareConturiTests
{
    private const StringComparison Text = StringComparison.Ordinal;

    // the SQL of the page the service asks for; with "pagina" false, the same filter over the ids (as for the count),
    // in capital letters, so that the assertions do not depend on how the provider writes the keywords
    private static string Sql(FiltruConturi filtru, bool pagina = true)
    {
        var optiuni = new DbContextOptionsBuilder<GreenLootDbContext>()
            .UseMySql("Server=127.0.0.1;Port=1;Database=greenloot_nu_se_conecteaza", new MySqlServerVersion(new Version(8, 4, 0)))
            .UseSnakeCaseNamingConvention()
            .Options;

        using var db = new GreenLootDbContext(optiuni);
        var conturi = db.Users.AsNoTracking().FiltratePrin(filtru);
        var interogare = pagina ? conturi.PaginaDeListat(filtru).ToQueryString() : conturi.Select(u => u.Id).ToQueryString();

        return interogare.ToUpperInvariant();
    }

    private static int DeCateOri(string text, string parte) => text.Split(parte).Length - 1;

    // ---------- the shape of the page ----------

    [Fact]
    public void Pagina_SeTraducePeTabelulUtilizator_FaraSISTEM_OrdonataSiPaginata()
    {
        var sql = Sql(new FiltruConturi(null, 2, 20, null, null));

        Assert.Contains("UTILIZATOR", sql, Text);
        Assert.Contains("<> 'SISTEM'", sql, Text);                                 // the SISTEM account is left out
        Assert.DoesNotContain("LIKE", sql, Text);                                  // no search, no LIKE
        Assert.Matches(@"ORDER BY .*EMAIL.*ID", sql);                              // by e-mail, then by id
        Assert.Matches(@"LIMIT (20 OFFSET 20|20, 20)", sql);                       // page 2, with 20 per page
    }

    [Fact]
    public void PaginaDinUrma_NuDepasesteTipulIntreg()
    {
        var sql = Sql(new FiltruConturi(null, int.MaxValue, 100, null, null));

        Assert.Matches(@"LIMIT (100 OFFSET 2147483647|2147483647, 100)", sql);
    }

    [Fact]
    public void Pagina_AduceDoarDateleUnuiContAdmin_FaraValoareaParolei()
    {
        var sql = Sql(new FiltruConturi(null, 1, 20, null, null));

        // the password hash is never fetched as a value: it appears once, in the test of its presence
        Assert.Equal(1, DeCateOri(sql, "PASSWORD_HASH"));
        Assert.Matches(@"PASSWORD_HASH`\s+IS NOT NULL", sql);
        Assert.Contains("LOCKOUT_END", sql, Text);
        Assert.Contains("CREAT_LA", sql, Text);
        Assert.Contains("COALESCE(`U`.`EMAIL`, '')", sql, Text);                   // a missing e-mail comes as an empty text
    }

    // ---------- the search ----------

    [Fact]
    public void Cautarea_TreiLIKECuLOWERPeEmailNumeSiPrenume_AcelasiModel()
    {
        var sql = Sql(new FiltruConturi("Popescu", 1, 20, null, null));

        Assert.Equal(3, DeCateOri(sql, " LIKE "));
        Assert.Equal(3, DeCateOri(sql, "LOWER("));        // on the column: the search ignores the case
        Assert.Equal(3, DeCateOri(sql, "'%POPESCU%'"));   // the text, in small letters in the query
        Assert.Equal(3, DeCateOri(sql, "ESCAPE '!'"));    // and "!" as the escape sign
        Assert.Matches(@"LOWER\(`[A-Z]`\.`EMAIL`\) LIKE '%POPESCU%'", sql);
        Assert.Matches(@"LOWER\(`[A-Z]`\.`NUME`\) LIKE '%POPESCU%'", sql);
        Assert.Matches(@"LOWER\(`[A-Z]`\.`PRENUME`\) LIKE '%POPESCU%'", sql);
    }

    [Fact]
    public void Cautarea_SemneleSpecialeAleLIKESuntScapate()
    {
        Assert.Equal("%a!%!_b!!%", InterogareConturi.ModelLike("a%_b!"));
        Assert.Equal("%plain%", InterogareConturi.ModelLike("PlAiN"));

        // the pattern is in the SQL exactly once per column, with its escaped signs
        var sql = Sql(new FiltruConturi("a%_b!", 1, 20, null, null), pagina: false);
        Assert.Equal(3, DeCateOri(sql, "'%A!%!_B!!%'"));
    }

    // ---------- the filters ----------

    [Fact]
    public void RolulSiStarea_AparInSQLCaNumeleMembrului()
    {
        var sql = Sql(new FiltruConturi("ana", 1, 50, RolUtilizator.COORDONATOR, StatusUtilizator.SUSPENDAT), pagina: false);

        // the members of the enums as they are stored (COORDONATOR, without an "i": the Romanian spelling)
        Assert.Contains($"= '{nameof(RolUtilizator.COORDONATOR)}'", sql, Text);
        Assert.Contains($"= '{nameof(StatusUtilizator.SUSPENDAT)}'", sql, Text);
        Assert.Contains($"<> '{nameof(RolUtilizator.SISTEM)}'", sql, Text);
        Assert.Equal(3, DeCateOri(sql, " LIKE "));
        Assert.DoesNotContain("ORDER BY", sql, Text);      // the count does not need an order
    }
}
