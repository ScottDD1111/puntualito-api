using CleanArchitecture.Infrastructure.Data.Seeders;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Data;

public static class InitialiserExtensions
{
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();
        await initialiser.InitialiseAsync();
    }

    public static async Task SeedTestDataAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var initialiser = scope.ServiceProvider.GetRequiredService<ApplicationDbContextInitialiser>();
        await initialiser.SeedTestDataAsync();
    }
}

public class ApplicationDbContextInitialiser
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<ApplicationDbContextInitialiser> _logger;

    public ApplicationDbContextInitialiser(
        ApplicationDbContext context, 
        ILogger<ApplicationDbContextInitialiser> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task InitialiseAsync()
    {
        try
        {
            _logger.LogInformation("Inicializando base de datos...");

            // 1. Aplicar migraciones
            if (_context.Database.GetPendingMigrations().Any())
            {
                _logger.LogInformation("Aplicando migraciones pendientes...");
                await _context.Database.MigrateAsync();
                _logger.LogInformation("Migraciones aplicadas exitosamente");
            }
            else
            {
                _logger.LogInformation("No hay migraciones pendientes");
            }

            // 2. Ejecutar seeding del sistema
            var seeder = new SystemDataSeeder(_context, 
                LoggerFactory.Create(builder => builder.AddConsole())
                    .CreateLogger<SystemDataSeeder>());
            
            await seeder.SeedAsync();

            _logger.LogInformation("Inicialización de base de datos completada");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante la inicialización de la base de datos");
            throw;
        }
    }

    public async Task SeedTestDataAsync()
    {
        try
        {
            _logger.LogInformation("Ejecutando seed de datos de prueba...");

            var testSeeder = new TestDataSeeder(_context,
                LoggerFactory.Create(builder => builder.AddConsole())
                    .CreateLogger<TestDataSeeder>());

            await testSeeder.SeedAsync();

            _logger.LogInformation("Seed de datos de prueba completado");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el seed de datos de prueba");
            throw;
        }
    }
}
