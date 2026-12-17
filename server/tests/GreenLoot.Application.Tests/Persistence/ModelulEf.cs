using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Collections;

namespace GreenLoot.Application.Tests.Persistence;

/// <summary>
/// The EF model of GreenLootDbContext, built once per test run without any database connection.
/// Building it only runs <c>OnModelCreating</c>; it never opens a connection.
/// The options are the ones Infrastructure.DependencyInjection uses (MySQL 8.4, snake_case names),
/// except that the server version is always given explicitly, so Pomelo never tries to detect it.
/// The full, design-time model is exposed: EF leaves check constraints, seed data and value converters
/// out of the model the application uses at run time (the read-optimized one).
/// </summary>
internal static class ModelulEf
{
    // never used for a connection: nothing listens on port 1 and no account is named
    private const string SirDeConexiuneFictiv = "Server=127.0.0.1;Port=1;Database=greenloot_model_only";

    private static readonly Lazy<IModel> Modelul = new(BuildModel, LazyThreadSafetyMode.ExecutionAndPublication);

    public static IModel Model => Modelul.Value;

    private static IModel BuildModel()
    {
        var optiuni = new DbContextOptionsBuilder<GreenLootDbContext>()
            .UseMySql(SirDeConexiuneFictiv, new MySqlServerVersion(new Version(8, 4, 0)))
            .UseSnakeCaseNamingConvention()
            .Options;

        using var context = new GreenLootDbContext(optiuni);
        return context.GetService<IDesignTimeModel>().Model;
    }

    /// <summary>
    /// The rows an entity is seeded with through HasData, as entity instances.
    /// EF keeps a seed row as a dictionary of property name -> value.
    /// </summary>
    public static IReadOnlyList<T> Seed<T>() where T : class, new()
    {
        var tip = typeof(T);
        var entitate = Model.FindEntityType(tip)
            ?? throw new InvalidOperationException($"{tip.Name} is not in the model.");

        var randuri = new List<T>();
        foreach (var raw in entitate.GetSeedData())
        {
            if (raw is not IDictionary valori)
                throw new InvalidOperationException(
                    $"A seed row of {tip.Name} is stored as {raw.GetType().Name}, not as property values.");

            var rand = new T();
            foreach (DictionaryEntry intrare in valori)
            {
                var proprietate = tip.GetProperty((string)intrare.Key!)
                    ?? throw new InvalidOperationException($"{tip.Name} has no property {intrare.Key}.");

                proprietate.SetValue(rand, intrare.Value);
            }

            randuri.Add(rand);
        }

        return randuri;
    }
}
