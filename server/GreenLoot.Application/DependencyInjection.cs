using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Application;

public static class DependencyInjection
{
    // Serviciile din Application se înregistrează aici, de ex.:
    //   services.AddScoped<IActiuniService, ActiuniService>();
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        return services;
    }
}
