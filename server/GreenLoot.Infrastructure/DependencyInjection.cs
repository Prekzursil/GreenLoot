using GreenLoot.Application.Common;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<GreenLootDbContext>(options => options
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0)),
                mysql => mysql.EnableRetryOnFailure(10, TimeSpan.FromSeconds(5), null))
            .UseSnakeCaseNamingConvention());

        // Application folosește baza de date prin interfață; e același DbContext (aceeași instanță pe cerere)
        services.AddScoped<IGreenLootDbContext>(sp => sp.GetRequiredService<GreenLootDbContext>());

        // conturi și parole; autentificarea cu token pentru Angular se adaugă la pasul următor
        services.AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
            })
            .AddEntityFrameworkStores<GreenLootDbContext>();

        return services;
    }
}
