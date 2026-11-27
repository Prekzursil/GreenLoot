namespace GreenLoot.Application.Auth;

public interface IJwtTokenService
{
    TokenGenerat Genereaza(ContUtilizator cont);
}

public record TokenGenerat(string Token, DateTime ExpiraLa);
