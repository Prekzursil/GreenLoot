using GreenLoot.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace GreenLoot.Application.Common;

// Accesul la baza de date pentru serviciile din Application.
// Implementarea este GreenLootDbContext (Infrastructure); Application nu depinde de Infrastructure (Clean Architecture).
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

    // pentru tranzacții și SQL direct (ex. SELECT ... FOR UPDATE la înscriere)
    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
