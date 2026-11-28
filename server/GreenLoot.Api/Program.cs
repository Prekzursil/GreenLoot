using System.Text;
using GreenLoot.Application;
using GreenLoot.Application.Auth;
using GreenLoot.Infrastructure;
using GreenLoot.Infrastructure.Identity;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Lipsește ConnectionStrings:DefaultConnection");

// setările token-ului JWT (secțiunea 'Jwt'); fără cheie de semnare API-ul nu pornește
var sectiuneJwt = builder.Configuration.GetSection(JwtOptions.Sectiune);
var jwt = sectiuneJwt.Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.Cheie))
{
    throw new InvalidOperationException("Lipsește Jwt:Cheie");
}
builder.Services.Configure<JwtOptions>(sectiuneJwt);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// autentificare cu token JWT; rolul din token (coloana rol a utilizatorului) e folosit de [Authorize(Roles = ...)]
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // păstrează numele din token ('sub', 'email', 'role'), fără redenumirile Microsoft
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

if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        // aplică automat migrațiile, ca toată echipa să aibă schema la zi
        scope.ServiceProvider.GetRequiredService<GreenLootDbContext>().Database.Migrate();

        // conturi, instituții și acțiuni demonstrative (doar dacă nu există deja)
        await DateDemo.InitializeazaAsync(scope.ServiceProvider);
    }

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
