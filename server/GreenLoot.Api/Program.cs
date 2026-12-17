using System.Runtime.ExceptionServices;
using System.Text;
using GreenLoot.Api.Exceptions;
using GreenLoot.Api.Extensions;
using GreenLoot.Api.Middleware;
using GreenLoot.Application;
using GreenLoot.Application.Auth;
using GreenLoot.Infrastructure;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// corpul unei cerere HTTP are o limită mică (Api:LimitaCorpCerereOcteti, implicit 1 MB): nicio rută
// nu primește fișiere, iar formularele sunt scurte; cererile peste limită primesc 413
builder.WebHost.ConfigureKestrel(optiuni =>
    optiuni.Limits.MaxRequestBodySize = SetariPlatforma.LimitaCorpCerere(builder.Configuration));

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Lipsește ConnectionStrings:DefaultConnection");


// cheia JWT se verifică la pornire: minim 64 de caractere și nu cea publicată cândva în repository
// (vezi ValidareCheieJwt); se dă prin user secrets sau prin variabila de mediu Jwt__Cheie
var sectiuneJwt = builder.Configuration.GetSection(JwtOptions.Sectiune);
var jwt = ValidareCheieJwt.Citeste(builder.Configuration);
builder.Services.Configure<JwtOptions>(sectiuneJwt);

// documentația API (OpenAPI + Scalar): implicit deschisă în Development, închisă în rest
// (SetariPlatforma.DocumentatieApi)
var documentatieApi = SetariPlatforma.DocumentatieApi(builder.Configuration, builder.Environment);

// primul administrator al unei baze de date fără niciunul (Admin:Email și Admin:Parola): amândouă se citesc
// la pornire, iar când e dată numai una pornirea eșuează aici (SetariPlatforma.AdministratorInitial)
var administratorInitial = SetariPlatforma.AdministratorInitial(builder.Configuration);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString, builder.Configuration);
builder.Services.AddControllers(optiuni =>
{
    // mesajele de legare a modelului (o valoare care nu e număr, un câmp care lipsește din JSON) sunt, implicit,
    // în engleză; celelalte mesaj de validare sunt în română, deci și acestea acum. Câmpul se știe din cheia
    // erorii, deci mesajul nu mai repetă numele proprietății
    var mesaje = optiuni.ModelBindingMessageProvider;
    // la acest accessor primul parametru e valoarea primită, al doilea numele proprietății
    // valoarea e propriul text al clientului și se întoarce în răspuns: cel mult 100 de caractere din el
    mesaje.SetAttemptedValueIsInvalidAccessor((valoare, _) => $"Valoarea „{Scurt(valoare)}” nu este validă.");
    mesaje.SetNonPropertyAttemptedValueIsInvalidAccessor(valoare => $"Valoarea „{Scurt(valoare)}” nu este validă.");
    static string Scurt(string? valoare) => string.IsNullOrEmpty(valoare) ? "" : valoare.Length > 100 ? valoare[..100] + "…" : valoare;
    mesaje.SetValueMustBeANumberAccessor(_ => "Valoarea trebuie să fie un număr.");
    mesaje.SetNonPropertyValueMustBeANumberAccessor(() => "Valoarea trebuie să fie un număr.");
    mesaje.SetValueMustNotBeNullAccessor(_ => "Valoarea nu poate fi vidă.");
    mesaje.SetValueIsInvalidAccessor(_ => "Valoarea primită nu este validă.");
    mesaje.SetUnknownValueIsInvalidAccessor(_ => "Valoarea primită nu este validă.");
    mesaje.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Valoarea primită nu este validă.");
    mesaje.SetMissingBindRequiredValueAccessor(_ => "Valoarea este obligatorie.");
    mesaje.SetMissingKeyOrValueAccessor(() => "Valoarea este obligatorie.");
    mesaje.SetMissingRequestBodyRequiredValueAccessor(() => "Corpul cererii este obligatoriu.");
});
builder.Services.AddOpenApi();

// excepțiile netratate devin răspunsuri ProblemDetails, fără stivă de apeluri în afara dezvoltării
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<HandlerEroareReguliAfaceri>();
builder.Services.AddExceptionHandler<HandlerContBlocat>();
builder.Services.AddExceptionHandler<HandlerConflictDate>();
builder.Services.AddExceptionHandler<HandlerCerereRefuzata>();
builder.Services.AddExceptionHandler<HandlerEroareGenerica>();

// limita de cereri la autentificare, înregistrare și cererea de coordonator
builder.Services.AddLimitareCereri(builder.Configuration);

builder.Services.AddMemoryCache();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Cheie)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimeToken.Email,
            RoleClaimType = ClaimeToken.Rol
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

// în afara Development aplicația rulează în spatele unui reverse proxy (nginx), de la care primește
// adresa reală a clientului prin X-Forwarded-For; fără ele toate cererile ar avea adresa proxy-ului
// și limita de cereri ar fi una singură pentru toți. Proxy-ul e crezut doar pe loopback sau pe
// rețelele din Proxy:ReteleDeIncredere, ca un client care ajunge direct la aplicație să nu-și
// poată inventa adresa (vezi SetariPlatforma.AnteteTransmise)
if (!app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders(SetariPlatforma.AnteteTransmise(builder.Configuration));
    app.UseHsts();
}

// orice excepție netratată devine răspuns ProblemDetails (vezi HandlereErori). Doar în Development,
// cu documentația API deschisă, excepțiile necunoscute mai ajung la pagina pentru dezvoltatori,
// care arată stiva de apeluri
if (app.Environment.IsDevelopment() && documentatieApi)
{
    app.UseDeveloperExceptionPage();
}

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // aici ajunge doar o excepție pe care niciun handler nu a preluat-o, adică în Development cu
    // documentația deschisă: se rearuncă, ca să o afișeze pagina pentru dezvoltatori
    ExceptionHandler = context =>
    {
        context.Response.Clear();

        var eroare = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (eroare is not null)
        {
            ExceptionDispatchInfo.Capture(eroare).Throw();
        }

        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return Task.CompletedTask;
    }
});

// redirecționarea HTTPS e opțională (Https:Redirection, implicit oprită): în spatele unui proxy
// TLS se termină la proxy, iar în container aplicația ascultă doar pe HTTP (ASPNETCORE_HTTP_PORTS=8080)
if (SetariPlatforma.RedirectionareHttps(builder.Configuration))
{
    app.UseHttpsRedirection();
}

// migrările se aplică la pornire (Database:MigreazaLaPornire), cu reîncercare cât baza nu e gata
if (SetariPlatforma.MigreazaLaPornire(builder.Configuration))
{
    await MigrariBaza.AplicaCuReincercareAsync(app.Services, app.Logger, CancellationToken.None);
}

// datele demo se creează numai în Development și numai când Demo:Seed nu e oprit
if (SetariPlatforma.DateDemoCeruteInAfaraDezvoltarii(builder.Configuration, app.Environment))
{
    app.Logger.LogWarning("Demo:Seed e pornit, dar în afara mediului Development datele demo nu se creează");
}

if (SetariPlatforma.DateDemo(builder.Configuration, app.Environment))
{
    using var scope = app.Services.CreateScope();

    await DateDemo.InitializeazaAsync(scope.ServiceProvider);
    await DateDemo.AdaugaDateSprint2Async(scope.ServiceProvider);
    await DateDemoGamificare.InitializeazaAsync(scope.ServiceProvider);
    await DateDemoSprint3.InitializeazaAsync(scope.ServiceProvider);
    await DateDemoGamificare.CompleteazaInsigneAsync(scope.ServiceProvider);
}

// primul administrator (ContInitial): după migrări și după datele demo, în orice mediu, în faza în care se
// aplică migrările. Datele demo își fac propriul administrator; cu amândouă setările, cel configurat se
// adaugă lângă el
if (SetariPlatforma.MigreazaLaPornire(builder.Configuration))
{
    using var scope = app.Services.CreateScope();

    await ContInitial.AsiguraAsync(scope.ServiceProvider, administratorInitial);
}

// limita de cereri pentru autentificare, înregistrare și cererea de coordonator, înainte de
// autentificare, ca cererile în exces să fie refuzate fără lucru suplimentar
app.UseRateLimiter();
app.UseRouting();
app.UseAuthentication();

// contul din token trebuie să fie activ și cu același rol ca la autentificare
app.UseMiddleware<StareContMiddleware>();

app.UseAuthorization();
app.MapControllers();

// documentația API (OpenAPI + Scalar) doar când e deschisă (Api:Documentatie: implicit în Development)
if (documentatieApi)
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.Run();
