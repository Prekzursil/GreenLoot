using GreenLoot.Application.Actiuni;

namespace GreenLoot.Application.Evaluari;

public interface IEvaluariService
{
    Task<RezultatActiune<EvaluareRaspuns>> EvalueazaAsync(
        Guid voluntarId, Guid actiuneId, EvaluareRequest cerere, CancellationToken ct = default);
}
