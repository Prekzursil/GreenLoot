using GreenLoot.Application.Actiuni;
using GreenLoot.Application.Auth;
using GreenLoot.Application.CereriCoordonator;
using GreenLoot.Application.ContulMeu;
using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Inscrieri;
using GreenLoot.Application.Institutii;
using GreenLoot.Application.Joburi;
using GreenLoot.Application.Moderare;
using GreenLoot.Application.Notificari;
using GreenLoot.Application.PanouCoordonator;
using GreenLoot.Application.Progres;
using GreenLoot.Application.Validare;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLoot.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
       
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IActiuniService, ActiuniService>();
        services.AddScoped<IActiuniCoordonatorService, ActiuniCoordonatorService>();
        services.AddScoped<IInscrieriService, InscrieriService>();
        services.AddScoped<IGamificareService, GamificareService>();
        services.AddScoped<IProgresService, ProgresService>();
        services.AddScoped<IActualizareStatusuri, ActualizareStatusuri>();
        services.AddScoped<ICereriCoordonatorService, CereriCoordonatorService>();
        services.AddScoped<IInstitutiiService, InstitutiiService>();
        services.AddScoped<IModerareService, ModerareService>();
        services.AddScoped<IPanouCoordonatorService, PanouCoordonatorService>();
        services.AddScoped<IValidareService, ValidareService>();
        services.AddScoped<IContulMeuService, ContulMeuService>();
        services.AddScoped<IClasamenteService, ClasamenteService>();
        services.AddScoped<INotificariService, NotificariService>();
        return services;
    }
}
