using System.Text;
using CleanArchitecture.Application.Common;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Settings;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Infrastructure.Data;
using CleanArchitecture.Infrastructure.Data.Interceptors;
using CleanArchitecture.Infrastructure.Identity;
using CleanArchitecture.Infrastructure.Services;
using CleanArchitecture.Infrastructure.Services.Common;
using CleanArchitecture.Infrastructure.Services.Logger;
using CleanArchitecture.Infrastructure.Services.Earnings;
using CleanArchitecture.Infrastructure.Services.Schedule;
using CleanArchitecture.Infrastructure.Services.DeviceAttendance;
using CleanArchitecture.Infrastructure.Services.Storage;
using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CleanArchitecture.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        Guard.Against.Null(connectionString, message: "Connection string 'DefaultConnection' not found.");

        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddScoped<ISaveChangesInterceptor, DispatchDomainEventsInterceptor>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();
        services.AddScoped<ITenantModeService, TenantModeService>();
        services.AddScoped<ITenantContextService, TenantContextService>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<IGroupModeService, GroupModeService>();
        services.AddScoped<IFeatureFlagService, FeatureFlagService>();

        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.AddInterceptors(sp.GetServices<ISaveChangesInterceptor>());

            options.UseSqlServer(connectionString);
        });

        services.AddScoped<IApplicationDbContext>(provider => provider.GetRequiredService<ApplicationDbContext>());

        services.AddScoped<ApplicationDbContextInitialiser>();

        ConfigureOptions(services, configuration);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
            .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(configuration["Jwt:SecretKey"]!)),
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = false,
                    ValidateIssuerSigningKey = true
                };
            })
            .AddCookie(IdentityConstants.ApplicationScheme)
            .AddBearerToken(IdentityConstants.BearerScheme);

        services.AddAuthorizationBuilder();
        services.AddAuthorization(options =>
            options.AddPolicy(Policies.CanPurge, policy => policy.RequireRole(Roles.Administrator)));

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = 1;
                options.Password.RequiredUniqueChars = 1;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // Hangfire for background job processing (device attendance, dirty summaries)
        services.AddHangfire(config => config
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(
                configuration.GetConnectionString("DefaultConnection"),
                new SqlServerStorageOptions
                {
                    CommandBatchMaxTimeout = TimeSpan.FromMinutes(5),
                    SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
                    QueuePollInterval = TimeSpan.FromSeconds(15),
                    UseRecommendedIsolationLevel = true,
                    DisableGlobalLocks = true
                }
            )
        );
        services.AddHangfireServer();

        services.AddSingleton(TimeProvider.System);
        services.AddTransient<IJwtService, JwtService>();
        services.AddTransient<IIdentityService, IdentityService>();
        services.AddScoped<IAttendanceValidationService, AttendanceValidationService>();
        services.AddScoped<IAttendanceStateService, AttendanceStateService>();
        services.AddScoped<IScheduleResolutionService, ScheduleResolutionService>();
        services.AddScoped<IDailyAttendanceService, DailyAttendanceService>();
        services.AddScoped<IEarningsCalculationService, EarningsCalculationService>();
        services.AddSingleton<ILoggerContextAccessor, LoggerContextAccessor>();
        services.AddScoped<IAppLogger, AppLogger>();
        services.AddSingleton<IUriService, UriService>();
        services.AddHttpContextAccessor();

        // Device attendance processing services
        services.AddScoped<IDeviceAttendanceProcessor, DeviceAttendanceProcessor>();
        services.AddScoped<IDirtySummaryProcessor, DirtySummaryProcessor>();

        // ✅ NUEVO: CONFIGURAR PHOTO STORAGE SERVICES
        services.AddPhotoStorageServices(configuration);

        return services;
    }

    private static void ConfigureOptions(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtSettings>(configuration.GetSection("Jwt"));

        // Firma las URLs de las fotos. Singleton porque deriva la clave una sola vez al
        // construirse. Ver Application/Common/Interfaces/IFirmaDeFotos.cs.
        services.AddSingleton<IFirmaDeFotos, FirmaDeFotos>();
        services.Configure<AwsEmailSettings>(configuration.GetSection("AwsEmail"));
        services.Configure<SmtpSettings>(configuration.GetSection("SmtpSettings"));
        services.Configure<AzureAdSettings>(configuration.GetSection("AzureAd"));

        // ✅ NUEVO: CONFIGURAR PHOTO STORAGE SETTINGS
        services.Configure<PhotoStorageSettings>(configuration.GetSection(PhotoStorageSettings.Section));
    }

    // ✅ NUEVO: MÉTODO PARA CONFIGURAR PHOTO STORAGE
    private static IServiceCollection AddPhotoStorageServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Obtener el modo de storage configurado
        var storageMode = configuration.GetValue<string>("PhotoStorage:Mode")?.ToUpper() ?? "LOCAL";

        switch (storageMode)
        {
            case "AZURE":
                services.AddScoped<IPhotoStorageService, AzureBlobStorageService>();

                // Validar configuración Azure
                var azureConnectionString = configuration.GetValue<string>("PhotoStorage:Azure:ConnectionString");
                if (string.IsNullOrEmpty(azureConnectionString))
                {
                    throw new InvalidOperationException(
                        "Azure Blob Storage seleccionado pero PhotoStorage:Azure:ConnectionString no configurado. " +
                        "Agregue la connection string en appsettings.json o cambie PhotoStorage:Mode a 'Local'.");
                }

                // TODO: Agregar cuando se implemente Azure completamente
                // services.AddSingleton(x => new BlobServiceClient(azureConnectionString));

                break;

            case "LOCAL":
            default:
                services.AddScoped<IPhotoStorageService, LocalFileStorageService>();

                // Validar y crear directorio base si no existe
                var basePath = configuration.GetValue<string>("PhotoStorage:Local:BasePath") ?? "./uploads";
                var fullPath = Path.GetFullPath(basePath);

                if (!Directory.Exists(fullPath))
                {
                    Directory.CreateDirectory(fullPath);
                    Directory.CreateDirectory(Path.Combine(fullPath, "photos"));
                    Directory.CreateDirectory(Path.Combine(fullPath, "thumbnails"));
                }

                break;
        }

        return services;
    }
}
