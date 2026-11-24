using GreenLoot.Application;
using GreenLoot.Infrastructure;
using GreenLoot.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Lipsește ConnectionStrings:DefaultConnection");

builder.Services.AddApplication();
builder.Services.AddInfrastructure(connectionString);
builder.Services.AddControllers();
builder.Services.AddOpenApi();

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
app.UseAuthorization();
app.MapControllers();

app.Run();
