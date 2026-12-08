namespace GreenLoot.Application.Institutii;

public interface IInstitutiiService
{
    Task<IReadOnlyList<InstitutieDto>> ToateAsync(CancellationToken ct = default);
}

public record InstitutieDto(int Id, string Denumire);
