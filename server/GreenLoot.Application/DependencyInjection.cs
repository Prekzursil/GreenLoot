using GreenLoot.Application.Actiuni;
using GreenLoot.Application.AdminConturi;
using GreenLoot.Application.Anunturi;
using GreenLoot.Application.Auth;
using GreenLoot.Application.ContulMeu;
using GreenLoot.Application.CereriCoordonator;
using GreenLoot.Application.Clasamente;
using GreenLoot.Application.CoordonatoriApreciati;
using GreenLoot.Application.Gamificare;
using GreenLoot.Application.Evaluari;
using GreenLoot.Application.Inscrieri;
using GreenLoot.Application.Institutii;
using GreenLoot.Application.Istoric;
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
        services.AddScoped<IIstoricService, IstoricService>();
        services.AddScoped<IActualizareStatusuri, ActualizareStatusuri>();
        services.AddScoped<ICereriCoordonatorService, CereriCoordonatorService>();
        services.AddScoped<IEvaluariService, EvaluariService>();
        services.AddScoped<IInstitutiiService, InstitutiiService>();
        services.AddScoped<IModerareService, ModerareService>();
        services.AddScoped<IContulMeuService, ContulMeuService>();
        services.AddScoped<IPanouCoordonatorService, PanouCoordonatorService>();
        services.AddScoped<IValidareService, ValidareService>();
        services.AddScoped<IClasamenteService, ClasamenteService>();
        services.AddScoped<ICoordonatoriApreciatiService, CoordonatoriApreciatiService>();
        services.AddScoped<INotificariService, NotificariService>();
        services.AddScoped<IAnunturiService, AnunturiService>();
        services.AddScoped<IAdminConturiService, AdminConturiService>();
        return services;
    }
}
