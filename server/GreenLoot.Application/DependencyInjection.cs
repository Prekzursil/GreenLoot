using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Auth;
using Microsoft.Extensions.DependencyInjection;
using GreenLoot.Application.Inscrieri;

namespace GreenLoot.Application;

public static class DependencyInjection
{
    // Serviciile din Application se înregistrează aici, de ex.:
    //   services.AddScoped<IActiuniService, ActiuniService>();
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // autentificare și înregistrare (A1)
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IActiuniService, ActiuniService>();
        services.AddScoped<IInscrieriService, InscrieriService>();

        return services;
    }
}
