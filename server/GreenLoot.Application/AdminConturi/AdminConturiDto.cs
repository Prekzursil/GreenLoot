using GreenLoot.Application.Moderare;

namespace GreenLoot.Application.AdminConturi;

// o pagină din lista conturilor pe care administratorul le vede (GET api/admin/utilizatori)
public class UtilizatorListaDto
{
    public Guid Id { get; set; }
    public string Email { get; set; } = "";
    public string Nume { get; set; } = "";
    public string Prenume { get; set; } = "";
    public string Rol { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatLa { get; set; }

    // null când contul nu e blocat
    public DateTimeOffset? BlocatPanaLa { get; set; }

    // false la un cont fără parolă
    public bool AreParola { get; set; }

    // doar la un cont suspendat: motivul ultimei suspendări, din jurnalul de audit
    public string? MotivSuspendare { get; set; }
}

public class PaginaUtilizatoriDto
{
    public List<UtilizatorListaDto> Elemente { get; set; } = new();
    public int Total { get; set; }
    public int Pag { get; set; }
    public int PePagina { get; set; }
}

// cererile administratorului asupra conturilor. Câmpurile sunt text simplu, fără atribute de validare, și pot fi
// null: verificările sunt în ReguliAdminConturi și în serviciu, ca orice valoare care nu se potrivește (și una care
// trebuie căutată în baza de date) să dea 400 cu eroarea pe câmpul ei. Un text declarat fără „?” ar face
// frameworkul să refuze el însuși o valoare null, cu mesajul lui implicit, în engleză, înainte de regula noastră
public class ListaUtilizatoriRequest
{
    public string? Cautare { get; set; }
    public string? Pag { get; set; }
    public string? PePagina { get; set; }
    public string? Rol { get; set; }
    public string? Status { get; set; }
}

public class SuspendareRequest
{
    public string? Motiv { get; set; }
}

// al doilea administrator nu se înregistrează singur: nu dă parola (primește una temporară) nici consimțământ
public class CreareAdministratorRequest
{
    public string? Nume { get; set; }
    public string? Prenume { get; set; }
    public string? Email { get; set; }
    public int OrasId { get; set; }
}

// contul administratorului creat, pentru răspunsul 201: id, e-mail și parola temporară, care nu se mai
// întoarce nicăieri și nu se scrie nicăieri
public record AdministratorCreat(Guid Id, string Email, string ParolaTemporara);

// rezultatul unei decizii care întoarce și o valoare (parola temporară de la resetarea parolei, contul
// administratorului creat). Refuzul e cel din moderare, negăsit sau conflict, pe care controllerul îl
// transformă ca la moderare
public sealed class RezultatCuValoare<T>
{
    public RezultatModerare? Refuz { get; private init; }
    public T? Valoare { get; private init; }

    public bool Reusit => Refuz is null;

    public static RezultatCuValoare<T> Ok(T valoare) => new() { Valoare = valoare };

    public static RezultatCuValoare<T> Refuzat(RezultatModerare refuz) => new() { Refuz = refuz };
}
