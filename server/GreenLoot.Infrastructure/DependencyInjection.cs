using GreenLoot.Application.Auth;
using GreenLoot.Application.Common;
using GreenLoot.Application.Notificari;
using GreenLoot.Infrastructure.Emailuri;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Joburi;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using GreenLoot.Application.Validare;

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

        // conturi și parole (fără tabele de roluri: rolul e coloana rol a utilizatorului)
        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.Password.RequiredLength = 8;
        })
            .AddEntityFrameworkStores<GreenLootDbContext>()
            .AddErrorDescriber<EroriIdentityRo>();

        // autentificare (A1): conturile prin Identity, token-ul JWT
        // (setările Jwt se citesc în Program.cs, împreună cu validarea token-ului)
        services.AddScoped<IConturiService, ConturiService>();
        services.AddScoped<IDateVoluntari, DateVoluntariService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();

        // schimbările de status care depind doar de timp (APROBATA în DESFASURATA, DESFASURATA în NEVALIDATA)
        services.AddOptions<JoburiOptions>().BindConfiguration(JoburiOptions.Sectiune);
        services.AddHostedService<JobStatusuriActiuni>();

        // e-mailurile de notificare: se pun în coadă după commit și se trimit în fundal, pe SMTP (Mailpit în Docker)
        services.AddOptions<EmailOptions>().BindConfiguration(EmailOptions.Sectiune);
        services.AddSingleton<CoadaEmailuri>();
        services.AddSingleton<ICoadaEmailuri>(sp => sp.GetRequiredService<CoadaEmailuri>());
        services.AddHostedService<TrimitereEmailuri>();

        return services;
    }
}
