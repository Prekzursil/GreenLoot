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

if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        
        scope.ServiceProvider.GetRequiredService<GreenLootDbContext>().Database.Migrate();

        
        await DateDemo.InitializeazaAsync(scope.ServiceProvider);
        await DateDemo.AdaugaDateSprint2Async(scope.ServiceProvider);
        await DateDemoGamificare.InitializeazaAsync(scope.ServiceProvider);
        await DateDemoSprint3.InitializeazaAsync(scope.ServiceProvider);
        await DateDemoGamificare.CompleteazaInsigneAsync(scope.ServiceProvider);
    }

    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();
