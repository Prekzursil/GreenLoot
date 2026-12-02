using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Auth;
using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Inscrieri;
using GreenLoot.Application.Joburi;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
       
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IActiuniService, ActiuniService>();
        services.AddScoped<IInscrieriService, InscrieriService>();
        services.AddScoped<IGamificareService, GamificareServiceGol>();
        services.AddScoped<IActualizareStatusuri, ActualizareStatusuri>();
        return services;
    }
}
