using System.Text.Encodings.Web;
using System.Text.Json;
using GreenLoot.Domain.Entities;

namespace GreenLoot.Application.Common;

public static class JurnalAuditExtensions
{
    private static readonly JsonSerializerOptions Optiuni = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // diacriticele rămân lizibile
    };

    // Doar adaugă intrarea în DbContext. Se salvează la același SaveChanges cu decizia,
    // deci se salvează amândouă sau niciuna.
    public static void Jurnalizeaza(this IGreenLootDbContext db, Guid actorId, string operatie,
        string entitate, object entitateId, object? detalii = null)
    {
        db.JurnalAudit.Add(new JurnalAudit
        {
            ActorId = actorId,
            Operatie = operatie,
            Entitate = entitate,
            EntitateId = entitateId.ToString()!,
            Detalii = JsonSerializer.Serialize(detalii ?? new { }, Optiuni),
            La = DateTime.UtcNow
        });
    }
}