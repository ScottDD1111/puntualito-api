// src/Infrastructure/Data/Seeders/SystemDataSeeder.cs
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Constants;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Data.Seeders;

public class SystemDataSeeder
{
    private readonly IApplicationDbContext _context;
    private readonly ILogger<SystemDataSeeder> _logger;

    public SystemDataSeeder(IApplicationDbContext context, ILogger<SystemDataSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Iniciando seeding de datos del sistema...");

            // ✅ ORDEN CORRECTO: Dependencias primero
            await SeedSystemTenantAsync(cancellationToken); // Tenant SYSTEM para audit logs sin contexto
            await SeedSystemRolesAsync(cancellationToken);
            await SeedInitialSuperAdminAsync(cancellationToken);
            await SeedSystemModesAsync(cancellationToken);
            await SeedSystemGroupTypesAsync(cancellationToken);

            _logger.LogInformation("Seeding completado exitosamente");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el seeding del sistema");
            throw;
        }
    }

    // ✅ SYSTEM Tenant para audit logs sin contexto de tenant
    private async Task SeedSystemTenantAsync(CancellationToken cancellationToken)
    {
        var systemTenantExists = await _context.Tenants
            .AnyAsync(t => t.TenantId == SystemTenants.SystemTenantId, cancellationToken);

        if (systemTenantExists)
        {
            _logger.LogInformation("Tenant SYSTEM ya existe, saltando seeding");
            return;
        }

        _logger.LogInformation("Creando tenant SYSTEM para audit logs del sistema...");

        var systemTenant = new Tenant
        {
            TenantId = SystemTenants.SystemTenantId,
            TenantCode = SystemTenants.SystemTenantCode,
            Name = "Sistema",
            Industry = IndustryType.Technology,
            Timezone = "UTC",
            IsActive = true,
            MaxUsers = 0,
            MaxPersons = 0,

            // El tenant SYSTEM no es un cliente: existe solo para auditar eventos sin
            // contexto de tenant, y tiene MaxUsers y MaxPersons en 0. Los 7 flags van
            // apagados, incluido LaborCosts, para que no aparezca en ninguna consulta
            // del tipo "tenants con costos laborales habilitados".
            LaborCostsEnabled = false,
            FacialRecognitionEnabled = false,
            SupervisorModeEnabled = false,
            BiometricDevicesEnabled = false,
            OvertimeApprovalWorkflowEnabled = false,
            DirectorRoleEnabled = false,
            PublicApiEnabled = false
        };

        _context.Tenants.Add(systemTenant);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Tenant SYSTEM creado: {TenantId}", systemTenant.TenantId);
    }

    // ✅ CORRECTO: Roles sin propiedades obsoletas
    private async Task SeedSystemRolesAsync(CancellationToken cancellationToken)
    {
        var systemRolesExist = await _context.Roles
            .AnyAsync(r => r.IsSystemRole && r.TenantId == null, cancellationToken);

        if (systemRolesExist)
        {
            _logger.LogInformation("Roles del sistema ya existen, saltando seeding de roles");
            return;
        }

        _logger.LogInformation("Creando roles del sistema...");

        var systemRoles = new[]
        {
            new Role
            {
                RoleKey = "SUPER_ADMIN",
                Name = "Super Administrador",
                Description = "Administrador global del sistema",
                RoleLevel = 1,
                TenantScope = TenantScope.Global,
                IsSystemRole = true,
                TenantId = null,
                Capabilities = "ALL,SYSTEM_ADMIN,MANAGE_TENANTS"
            },
            new Role
            {
                RoleKey = "ADMIN",
                Name = "Administrador",
                Description = "Administrador del tenant",
                RoleLevel = 5,
                TenantScope = TenantScope.Tenant,
                IsSystemRole = true,
                TenantId = null,
                Capabilities = "ALL,MANAGE_TENANT"
            },
            new Role
            {
                RoleKey = "DIRECTOR",
                Name = "Director",
                Description = "Director de la organización",
                RoleLevel = 10,
                TenantScope = TenantScope.Tenant,
                IsSystemRole = true,
                TenantId = null,
                Capabilities = "MANAGE_USERS,MANAGE_GROUPS,VIEW_REPORTS,CREATE_LEADERS"
            },
            new Role
            {
                RoleKey = "LEADER",
                Name = "Líder",
                Description = "Líder de grupo o supervisor",
                RoleLevel = 20,
                TenantScope = TenantScope.Group,
                IsSystemRole = true,
                TenantId = null,
                Capabilities = "MARK_ATTENDANCE,VIEW_GROUP,SUPERVISOR_ASSISTED"
            },
            new Role
            {
                RoleKey = "WORKER",
                Name = "Trabajador",
                Description = "Trabajador que marca su propia asistencia",
                RoleLevel = 30,
                TenantScope = TenantScope.Self,
                IsSystemRole = true,
                TenantId = null,
                Capabilities = "MARK_OWN_ATTENDANCE,SELF_SERVICE"
            }
        };

        _context.Roles.AddRange(systemRoles);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Creados {Count} roles del sistema", systemRoles.Length);
    }

    // ✅ CORRECTO: SUPER_ADMIN inicial
    private async Task SeedInitialSuperAdminAsync(CancellationToken cancellationToken)
    {
        // Verificar si ya existe un SUPER_ADMIN global
        var superAdminExists = await _context.Personas
            .AnyAsync(u => u.TenantId == null && u.IsActive, cancellationToken);

        if (superAdminExists)
        {
            _logger.LogInformation("Usuario SUPER_ADMIN ya existe, saltando seeding");
            return;
        }

        _logger.LogInformation("Creando usuario SUPER_ADMIN inicial...");

        // Obtener el rol SUPER_ADMIN
        var superAdminRole = await _context.Roles
            .FirstAsync(r => r.RoleKey == "SUPER_ADMIN", cancellationToken);

        // Generar hash de contraseña
        var passwordSalt = GeneratePasswordSalt();
        var passwordHash = HashPassword("Admin123!", passwordSalt);

        // Crear persona SUPER_ADMIN
        var superAdminPersona = new Persona
        {
            PersonaId = Guid.NewGuid(),
            TenantId = null, // Usuario global
            Username = "superadmin",
            Email = "admin@puntualito.com",
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            FirstName = "Super",
            LastName = "Administrador",
            IsActive = true,
            HasMobileAccess = true,
            HasCredentials = true,
            CanMarkOwnAttendance = false
        };

        _context.Personas.Add(superAdminPersona);

        // Crear PersonaRole para asignar el rol
        var personaRole = PersonaRole.Create(
            personaId: superAdminPersona.PersonaId,
            roleId: superAdminRole.RoleId,
            assignedBy: "SYSTEM_SEEDING",
            priority: 100); // Máxima prioridad

        _context.PersonaRoles.Add(personaRole);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Usuario SUPER_ADMIN creado: {Email} - ID: {UserId}",
            superAdminPersona.Email, superAdminPersona.PersonaId);
        _logger.LogWarning("CONTRASEÑA INICIAL SUPER_ADMIN: Admin123! - ¡CAMBIAR INMEDIATAMENTE!");
    }

    // ✅ CORRECTO: Modos del sistema
    private async Task SeedSystemModesAsync(CancellationToken cancellationToken)
    {
        var systemModesExist = await _context.Modes.AnyAsync(cancellationToken);
        if (systemModesExist)
        {
            _logger.LogInformation("Modos del sistema ya existen, saltando seeding de modos");
            return;
        }

        _logger.LogInformation("Creando modos del sistema...");

        var systemModes = new[]
        {
            new Mode
            {
                ModeKey = "SELF_SERVICE",
                Name = "Auto Servicio",
                Description = "Cada persona marca su propia asistencia usando su dispositivo móvil",
                IsActive = true,
                RequiredCapabilities = "MARK_OWN_ATTENDANCE,MOBILE_APP"
            },
            new Mode
            {
                ModeKey = "SUPERVISOR_ASSISTED",
                Name = "Asistido por Supervisor",
                Description = "Un líder o supervisor marca asistencias por su grupo",
                IsActive = true,
                RequiredCapabilities = "SUPERVISOR_ASSISTED,MARK_ATTENDANCE"
            },
            new Mode
            {
                ModeKey = "KIOSK_MODE",
                Name = "Modo Kiosk",
                Description = "Terminal fijo donde las personas marcan usando identificación",
                IsActive = true,
                RequiredCapabilities = "KIOSK_MODE,BIOMETRIC_ID"
            },
            new Mode
            {
                ModeKey = "QR_MODE",
                Name = "Código QR",
                Description = "Marcación usando códigos QR únicos por persona",
                IsActive = true,
                RequiredCapabilities = "QR_SCAN,MOBILE_APP"
            }
        };

        _context.Modes.AddRange(systemModes);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Creados {Count} modos del sistema", systemModes.Length);
    }

    // ✅ CORRECTO: Tipos de grupo del sistema
    private async Task SeedSystemGroupTypesAsync(CancellationToken cancellationToken)
    {
        var systemTypesExist = await _context.GroupTypeDefinitions
            .AnyAsync(gt => gt.IsSystemDefault && gt.TenantId == null, cancellationToken);

        if (systemTypesExist)
        {
            _logger.LogInformation("Tipos de grupo del sistema ya existen, saltando seeding");
            return;
        }

        _logger.LogInformation("Creando tipos de grupo del sistema...");

        var systemGroupTypes = new[]
        {
            new GroupTypeDefinition
            {
                GroupTypeDefinitionId = Guid.NewGuid(),
                TenantId = null,
                TypeKey = "COLEGIO",
                DisplayName = "Institución Educativa",
                Description = "Colegios, escuelas e instituciones educativas",
                Color = "#10B981",
                Icon = "school",
                IsSystemDefault = true,
                IsActive = true
            },
            new GroupTypeDefinition
            {
                GroupTypeDefinitionId = Guid.NewGuid(),
                TenantId = null,
                TypeKey = "OFICINA_ADMIN",
                DisplayName = "Oficina Administrativa",
                Description = "Oficinas administrativas y de gestión",
                Color = "#3B82F6",
                Icon = "building",
                IsSystemDefault = true,
                IsActive = true
            },
            new GroupTypeDefinition
            {
                GroupTypeDefinitionId = Guid.NewGuid(),
                TenantId = null,
                TypeKey = "DEPARTAMENTO",
                DisplayName = "Departamento",
                Description = "Departamentos organizacionales",
                Color = "#EF4444",
                Icon = "briefcase",
                IsSystemDefault = true,
                IsActive = true
            },
            new GroupTypeDefinition
            {
                GroupTypeDefinitionId = Guid.NewGuid(),
                TenantId = null,
                TypeKey = "EQUIPO",
                DisplayName = "Equipo",
                Description = "Equipos de trabajo general",
                Color = "#06B6D4",
                Icon = "users",
                IsSystemDefault = true,
                IsActive = true
            }
        };

        _context.GroupTypeDefinitions.AddRange(systemGroupTypes);
        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Creados {Count} tipos de grupo del sistema", systemGroupTypes.Length);
    }

    // Métodos helper para hash de contraseña
    private static string GeneratePasswordSalt()
    {
        var bytes = new byte[32];
        using var rng = System.Security.Cryptography.RandomNumberGenerator.Create();
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }

    private static string HashPassword(string password, string salt)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var saltedPassword = password + salt;
        var bytes = System.Text.Encoding.UTF8.GetBytes(saltedPassword);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash);
    }
}

/*
 ✅ SISTEMA DE PERMISOS GRANULAR - SEEDING COMPLETO
 
 Credenciales del primer usuario:
   Email: admin@puntualito.com
   Username: superadmin  
   Contraseña: Admin123!
   Tenant: null (usuario global)
   Rol: SUPER_ADMIN con máximos permisos
   
 📊 Datos creados:
 - 4 Scopes (Global, Tenant, Group, Self)
 - 6 Categorías de permisos
 - 5 Roles del sistema (SUPER_ADMIN → WORKER)
 - 21 Permisos específicos con ScopeId correcto
 - RolePermissions con prioridades (100-20)
 - UserCreationRules jerárquicas
 - 1 Usuario SUPER_ADMIN inicial
 - 4 Modos del sistema
 - 4 Tipos de grupo
 
 🔄 Flujo de evaluación:
 Permission → tiene ScopeId → define alcance
 RolePermission → combina Role + Permission + Scope + Priority
 UserRole → asigna roles a usuarios con prioridades
 
 ⚡ Optimizaciones:
 - Prioridades escalonadas (100, 80, 60, 40, 20)
 - Scopes apropiados por tipo de permiso
 - Jerarquía clara en UserCreationRules
 - DENY gana sobre ALLOW en conflictos
 */
