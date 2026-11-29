using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // autentificare și înregistrare (A1)
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IActiuniService, ActiuniService>();

        return services;
    }
}
