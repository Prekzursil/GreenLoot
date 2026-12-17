using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Joburi;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using GreenLoot.Application.Validare;
using Microsoft.Extensions.Configuration;

namespace GreenLoot.Infrastructure;

public static class DependencyInjection
{
    // configurația e opțională: de acolo vin setările de blocare a contului (Auth:BlocajIncercari, Auth:BlocajMinute)
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, string connectionString, IConfiguration? configuratie = null)
    {
        services.AddDbContext<GreenLootDbContext>(options => options
            .UseMySql(connectionString, new MySqlServerVersion(new Version(8, 4, 0)),
                mysql => mysql.EnableRetryOnFailure(10, TimeSpan.FromSeconds(5), null))
            .UseSnakeCaseNamingConvention());

        // Application folosește baza de date prin interfață; e același DbContext (aceeași instanță pe cerere)
        services.AddScoped<IGreenLootDbContext>(sp => sp.GetRequiredService<GreenLootDbContext>());

        // conturi și parole (fără tabele de roluri: rolul e coloana rol a utilizatorului)
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;

            // parola: cel puțin 8 caractere, cu cifră, literă mare, literă mică și caracter special,
            // aceleași reguli care se afișează în formularul de înregistrare
            options.Password.RequiredLength = 8;
            options.Password.RequireDigit = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireNonAlphanumeric = true;

            // blocarea contului după prea multe parole greșite la autentificare (vezi BlocareCont)
            options.Lockout.MaxFailedAccessAttempts = configuratie?.GetValue(BlocareCont.CheieIncercari, BlocareCont.IncercariImplicite)
                ?? BlocareCont.IncercariImplicite;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(
                configuratie?.GetValue(BlocareCont.CheieMinute, BlocareCont.MinuteImplicite) ?? BlocareCont.MinuteImplicite);
        })
            .AddEntityFrameworkStores<GreenLootDbContext>()
            .AddErrorDescriber<EroriIdentityRo>();

        // autentificare (A1): conturile prin Identity, token-ul JWT
        // (setările Jwt se citesc în Program.cs, împreună cu validarea token-ului)
        services.AddScoped<IConturiService, ConturiService>();
        services.AddScoped<IDateVoluntari, DateVoluntariService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        // rolul și starea curentă ale contului, pentru verificarea de la fiecare cerere autentificată
        services.AddMemoryCache();
        services.AddScoped<IStareContActuala, StareContActualaService>();

        // numărătoarea încercărilor eșuate de autentificare (pentru blocarea contului)
        services.AddScoped<IncercariAutentificare>();

        // schimbările de status care depind doar de timp (APROBATA în DESFASURATA, DESFASURATA în NEVALIDATA)
        services.AddOptions<JoburiOptions>().BindConfiguration(JoburiOptions.Sectiune);
        services.AddHostedService<JobStatusuriActiuni>();

        return services;
    }
}
