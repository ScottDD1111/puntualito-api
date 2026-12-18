using CleanArchitecture.Application;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Infrastructure;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Web;
using Serilog;
using Serilog.Sinks.SystemConsole.Themes;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Infrastructure.Middleware;
using CleanArchitecture.Web.Middleware;
using CleanArchitecture.Web.Endpoints;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Comenzando configuración de servicios...");

// Add services to the container.
try
{
    Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Configurando Key Vault...");
    builder.Services.AddKeyVaultIfConfigured(builder.Configuration);
    Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Key Vault OK");
}
catch (Exception ex)
{
    Console.WriteLine($"[STARTUP] Key Vault falló (no crítico): {ex.Message}");
}

Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Registrando Application services...");
builder.Services.AddApplicationServices();
Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Registrando Infrastructure services...");
builder.Services.AddInfrastructureServices(builder.Configuration);
Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Registrando Web services...");
builder.Services.AddWebServices();

builder.Services.AddControllers(options =>
{
    options.Filters.Add(new IgnoreAntiforgeryTokenAttribute());
})
.AddJsonOptions(options =>
{
    // Permitir que los enums se serialicen/deserialicen como strings
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Configure JSON for minimal APIs
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.PropertyNameCaseInsensitive = true;
});

// ⬇️⬇️⬇️ AGREGAR CORS AQUÍ ⬇️⬇️⬇️
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});
// ⬆️⬆️⬆️ FIN CORS ⬆️⬆️⬆️

builder.Host.UseSerilog((context, config) =>
{
    config
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(theme: AnsiConsoleTheme.Code);
});

Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Building app...");
var app = builder.Build();
Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — App built OK");

// ✅ EJECUTAR MIGRACIONES EN TODOS LOS AMBIENTES (no solo Development)
try
{
    Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Inicializando DB y aplicando migraciones...");
    await app.InitialiseDatabaseAsync();
    Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — DB inicializada OK");
}
catch (Exception ex)
{
    Console.Error.WriteLine($"[STARTUP] ERROR en DB init: {ex}");
    // No lanzar — permitir que la app arranque para que el health check responda
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    Console.WriteLine("Aplicando seed de desarrollo...");
    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    // Seed de datos de prueba si se especifica SEED_TEST_DATA=true
    var seedTestData = Environment.GetEnvironmentVariable("SEED_TEST_DATA");
    if (seedTestData?.ToLower() == "true" || args.Contains("--seed-test-data"))
    {
        Console.WriteLine("=== SEEDING TEST DATA (Marvel & Football) ===");
        await app.SeedTestDataAsync();
        Console.WriteLine("=== TEST DATA SEEDED ===");
    }

    Console.WriteLine("Seed aplicado correctamente.");
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseHealthChecks("/health");
app.UseStaticFiles();

// ⬇️⬇️⬇️ AGREGAR UseCors ANTES DE UseAuthentication ⬇️⬇️⬇️
app.UseCors("AllowAll");
// ⬆️⬆️⬆️ FIN ⬆️⬆️⬆️

app.UseSwaggerUi(settings =>
{
    settings.Path = "/api";
    settings.DocumentPath = "/api/specification.json";
});

app.UseExceptionHandler(options => { });
app.UseMiddleware<RequestInterceptor>();
app.UseMiddleware<ApiKeyAuthMiddleware>();
app.UseAuthentication();
app.UseMiddleware<TenantMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller}/{action=Index}/{id?}");

app.MapRazorPages();
app.MapEndpoints();
app.MapGroup("/api/v1").MapPublicApiEndpoints();
app.Map("/", () => Results.Redirect("/api"));
app.MapFallbackToFile("index.html");

// Hangfire deshabilitado — consume cuota F1
// app.UseHangfireDashboard("/hangfire", new DashboardOptions
// {
//     Authorization = [new AllowAllDashboardAuthorization()],
//     DashboardTitle = "Dashboard Jobs Execution"
// });

Console.WriteLine($"[STARTUP] {DateTime.UtcNow:HH:mm:ss.fff} — Calling app.Run()...");
app.Run();

public partial class Program { }
