using System.Text.RegularExpressions;
using GreenLoot.Application.Auth;
using GreenLoot.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace GreenLoot.Infrastructure.Identity;

// Interogarea listei de conturi pe care administratorul o vede (ConturiService.CautaAsync), ca extensii peste
// rândurile conturilor: fără SISTEM, cu căutarea și cu filtrele, apoi ordonate, paginate și aduse ca ContAdmin.
// Stă separat de citire, ca SQL-ul produs să poată fi văzut și fără o bază de date (ToQueryString).
public static class InterogareConturi
{
    // conturile din listă, înainte de paginare: fără contul SISTEM, cu căutarea și cu filtrele
    public static IQueryable<ApplicationUser> FiltratePrin(this IQueryable<ApplicationUser> conturi, FiltruConturi filtru)
    {
        conturi = conturi.Where(u => u.Rol != RolUtilizator.SISTEM);

        // căutarea se potrivește în e-mail, nume sau prenume fără să țină seama de majuscule (LOWER pe
        // amândouă părțile)
        if (filtru.Cautare is not null)
        {
            var model = ModelLike(filtru.Cautare);
            conturi = conturi.Where(u =>
                EF.Functions.Like(u.Email!.ToLower(), model, "!")
                || EF.Functions.Like(u.Nume.ToLower(), model, "!")
                || EF.Functions.Like(u.Prenume.ToLower(), model, "!"));
        }

        if (filtru.Rol is { } rol)
        {
            conturi = conturi.Where(u => u.Rol == rol);
        }

        if (filtru.Status is { } status)
        {
            conturi = conturi.Where(u => u.Status == status);
        }

        return conturi;
    }

    // o pagină a listei, ordonată după e-mail și (la e-mailuri asemenea) după id, ca ordinea să fie mereu aceeași
    public static IQueryable<ContAdmin> PaginaDeListat(this IQueryable<ApplicationUser> conturi, FiltruConturi filtru)
    {
        // pagina cerută poate fi oricât de mare: numărul de rânduri sărite nu depășește tipul întreg
        var sarite = (int)Math.Min((long)(filtru.Pag - 1) * filtru.PePagina, int.MaxValue);

        return conturi
            .OrderBy(u => u.Email).ThenBy(u => u.Id)
            .Skip(sarite)
            .Take(filtru.PePagina)
            .Select(u => new ContAdmin(u.Id, u.Email ?? "", u.Nume, u.Prenume, u.Rol, u.Status, u.CreatLa,
                u.LockoutEnd, u.PasswordHash != null));
    }

    // modelul pentru LIKE, cu „!” ca semn de scăpare (ESCAPE '!'): textul căutat între %, cu semnele lui
    // speciale (% _ !) scăpate, ca să conteze ca atare. „!” în locul backslash-ului: într-un literal din MySQL
    // backslash e el însuși semn de scăpare, deci un ESCAPE '\' ar depinde de cum scrie providerul literalul
    public static string ModelLike(string text) => "%" + Regex.Replace(text.ToLowerInvariant(), @"[%_!]", "!$0") + "%";
}
