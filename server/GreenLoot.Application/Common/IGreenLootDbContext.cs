using GreenLoot.Domain.Entities;
using GreenLoot.Domain.Entities.Vederi;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace GreenLoot.Application.Common;

// Accesul la date din Application, fără dependență de Infrastructure (Clean Architecture).
// Implementată de GreenLootDbContext.
public interface IGreenLootDbContext
{
    DbSet<Regiune> Regiuni { get; }
    DbSet<Oras> Orase { get; }
    DbSet<Institutie> Institutii { get; }
    DbSet<ProfilVoluntar> ProfiluriVoluntar { get; }
    DbSet<ProfilCoordonator> ProfiluriCoordonator { get; }
    DbSet<Material> Materiale { get; }
    DbSet<Actiune> Actiuni { get; }
    DbSet<ActiuneMaterial> ActiuniMateriale { get; }
    DbSet<Inscriere> Inscrieri { get; }
    DbSet<Cantitate> Cantitati { get; }
    DbSet<JurnalAudit> JurnalAudit { get; }

    // gamificare
    DbSet<Nivel> Niveluri { get; }
    DbSet<ParametruGamificare> ParametriGamificare { get; }
    DbSet<TranzactiePuncte> TranzactiiPuncte { get; }

    // Sprint 3: insigne, recunoașteri (boost), feedback, notificări
    DbSet<Insigna> Insigne { get; }
    DbSet<InsignaObtinuta> InsigneObtinute { get; }
    DbSet<Recunoastere> Recunoasteri { get; }
    DbSet<FolosireBoost> FolosiriBoost { get; }
    DbSet<Feedback> Feedbackuri { get; }
    DbSet<Notificare> Notificari { get; }

    // view-uri, doar citire (raport, 6.6)
    DbSet<BoostDisponibil> BoosturiDisponibile { get; }
    DbSet<ScorCoordonator> ScoruriCoordonatori { get; }
    DbSet<ClasamentRegiune> ClasamentRegiuni { get; }

    // tranzacții explicite (SELECT ... FOR UPDATE la înscriere, validare, moderare)
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
