// src/Infrastructure/Data/Seed/TestDataSeeder.cs
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Data.Seeders;

/// <summary>
/// Seeder de datos de prueba con superheroes de Marvel y futbolistas
/// </summary>
public class TestDataSeeder
{
    private readonly IApplicationDbContext _context;
    private readonly ILogger<TestDataSeeder> _logger;

    public TestDataSeeder(IApplicationDbContext context, ILogger<TestDataSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("=== INICIANDO SEED DE DATOS DE PRUEBA ===");

            // Verificar si ya existe el tenant de prueba
            var existingTenant = await _context.Tenants
                .FirstOrDefaultAsync(t => t.TenantCode == "HEROES-FC", cancellationToken);

            if (existingTenant != null)
            {
                _logger.LogWarning("El tenant HEROES-FC ya existe. Saltando seed.");
                return;
            }

            // 1. Crear Tenant
            var tenant = await CreateTenantAsync(cancellationToken);

            // 2. Crear Categorias de Empleados
            var categories = await CreateCategoriesAsync(tenant.TenantId, cancellationToken);

            // 3. Crear Admin del Tenant (sin grupo)
            var admin = await CreateAdminPersonaAsync(tenant.TenantId, cancellationToken);

            // 4. Crear Directores PRIMERO (sin grupo asignado todavía)
            var marvelDirector = await CreateDirectorAsync(tenant.TenantId, null, "Nick", "Fury", "nick.fury@heroes-fc.com", cancellationToken);
            var footballDirector = await CreateDirectorAsync(tenant.TenantId, null, "Pep", "Guardiola", "pep.guardiola@heroes-fc.com", cancellationToken);

            // 5. Crear Grupos con los DirectorPersonaIds reales
            var (marvelGroup, footballGroup) = await CreateGroupsAsync(
                tenant.TenantId,
                marvelDirector.PersonaId,
                footballDirector.PersonaId,
                cancellationToken);

            // 6. Actualizar Directores con su grupo asignado
            marvelDirector.GroupId = marvelGroup.GroupId;
            footballDirector.GroupId = footballGroup.GroupId;
            await _context.SaveChangesAsync(cancellationToken);

            // 7. Crear Personas (Superheroes Marvel)
            await CreateMarvelHeroesAsync(tenant.TenantId, marvelGroup.GroupId, categories, cancellationToken);

            // 8. Crear Personas (Futbolistas)
            await CreateFootballersAsync(tenant.TenantId, footballGroup.GroupId, categories, cancellationToken);

            // 9. Crear Tarifas por Hora
            await CreateHourlyRatesAsync(tenant.TenantId, marvelGroup.GroupId, footballGroup.GroupId, categories, cancellationToken);

            // 10. Crear Turnos (ShiftTemplates)
            var shifts = await CreateShiftTemplatesAsync(tenant.TenantId, cancellationToken);

            // 11. Crear Dispositivos de prueba
            var devices = await CreateDevicesAsync(tenant.TenantId, marvelGroup.GroupId, footballGroup.GroupId, cancellationToken);

            // 12. Crear Asignaciones de Turnos a Grupos
            await CreateScheduleAssignmentsAsync(tenant.TenantId, marvelGroup.GroupId, footballGroup.GroupId, shifts, cancellationToken);

            // 13. Crear Asistencias de los últimos 30 días
            await CreateAttendancesAsync(tenant.TenantId, marvelGroup.GroupId, footballGroup.GroupId, devices, shifts, cancellationToken);

            _logger.LogInformation("=== SEED DE DATOS DE PRUEBA COMPLETADO ===");
            _logger.LogInformation("Tenant: HEROES-FC");
            _logger.LogInformation("Admin: admin@heroes-fc.com / Admin123!");
            _logger.LogInformation("Director Marvel: nick.fury@heroes-fc.com / Admin123!");
            _logger.LogInformation("Director Football: pep.guardiola@heroes-fc.com / Admin123!");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error durante el seeding de datos de prueba");
            throw;
        }
    }

    private async Task<Tenant> CreateTenantAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando tenant HEROES-FC...");

        var tenant = new Tenant
        {
            TenantId = Guid.NewGuid(),
            TenantCode = "HEROES-FC",
            Name = "Heroes & Football Club",
            Industry = IndustryType.Services,
            Timezone = "America/Argentina/Buenos_Aires",
            IsActive = true,
            MaxUsers = 100,
            MaxPersons = 500,

            // Los 7 flags PRENDIDOS: este es el tenant de QA y tiene que poder ejercitar
            // todos los caminos. Ademas es coherente con lo que el seeder efectivamente
            // crea: categorias de empleado y tarifas (LaborCosts), un director
            // (DirectorRole), dispositivos (BiometricDevices) y todos los modos
            // habilitados (SupervisorMode).
            //
            // El caso "defaults de v1" lo cubre cualquier tenant creado por el endpoint,
            // asi que no hace falta un segundo tenant sembrado: apagar un flag para
            // probar el camino contrario es un UPDATE de una linea.
            LaborCostsEnabled = true,
            FacialRecognitionEnabled = true,
            SupervisorModeEnabled = true,
            BiometricDevicesEnabled = true,
            OvertimeApprovalWorkflowEnabled = true,
            DirectorRoleEnabled = true,
            PublicApiEnabled = true
        };

        _context.Tenants.Add(tenant);
        await _context.SaveChangesAsync(cancellationToken);

        // Habilitar modos para el tenant
        var modes = await _context.Modes.ToListAsync(cancellationToken);
        foreach (var mode in modes)
        {
            _context.TenantModes.Add(new TenantMode
            {
                TenantId = tenant.TenantId,
                ModeId = mode.ModeId,
                IsEnabled = true,
                Priority = mode.ModeId
            });
        }
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Tenant creado: {TenantCode}", tenant.TenantCode);
        return tenant;
    }

    private async Task<Dictionary<string, EmployeeCategory>> CreateCategoriesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando categorias de empleados...");

        var categories = new[]
        {
            new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Junior",
                Code = "JR",
                Description = "Empleado nivel entrada",
                Level = 1,
                Color = "#4CAF50",
                IsActive = true
            },
            new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Semi-Senior",
                Code = "SSR",
                Description = "Empleado nivel intermedio",
                Level = 3,
                Color = "#2196F3",
                IsActive = true
            },
            new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Senior",
                Code = "SR",
                Description = "Empleado nivel avanzado",
                Level = 5,
                Color = "#FF9800",
                IsActive = true
            },
            new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Lead",
                Code = "LEAD",
                Description = "Lider de equipo",
                Level = 7,
                Color = "#9C27B0",
                IsActive = true
            },
            new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Estrella",
                Code = "STAR",
                Description = "Empleado estrella / MVP",
                Level = 10,
                Color = "#E91E63",
                IsActive = true
            }
        };

        _context.EmployeeCategories.AddRange(categories);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Creadas {Count} categorias", categories.Length);

        return categories.ToDictionary(c => c.Code, c => c);
    }

    private async Task<(Group marvel, Group football)> CreateGroupsAsync(
        Guid tenantId,
        Guid marvelDirectorId,
        Guid footballDirectorId,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando grupos...");

        var groupType = await _context.GroupTypeDefinitions
            .FirstOrDefaultAsync(gt => gt.TypeKey == "EQUIPO", cancellationToken);

        var marvelGroup = new Group
        {
            GroupId = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Avengers",
            GroupTypeDefinitionId = groupType?.GroupTypeDefinitionId ?? Guid.Empty,
            DirectorPersonaId = marvelDirectorId,
            ModeKey = "SELF_SERVICE",
            IsActive = true
        };

        var footballGroup = new Group
        {
            GroupId = Guid.NewGuid(),
            TenantId = tenantId,
            Name = "Seleccion Argentina",
            GroupTypeDefinitionId = groupType?.GroupTypeDefinitionId ?? Guid.Empty,
            DirectorPersonaId = footballDirectorId,
            ModeKey = "SELF_SERVICE",
            IsActive = true
        };

        _context.Groups.Add(marvelGroup);
        _context.Groups.Add(footballGroup);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Grupos creados: Avengers, Seleccion Argentina");

        return (marvelGroup, footballGroup);
    }

    private async Task<Persona> CreateAdminPersonaAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando admin del tenant...");

        var adminRole = await _context.Roles.FirstAsync(r => r.RoleKey == "ADMIN", cancellationToken);
        var passwordSalt = GeneratePasswordSalt();
        var passwordHash = HashPassword("Admin123!", passwordSalt);

        var admin = new Persona
        {
            PersonaId = Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = "Stan",
            LastName = "Lee",
            Email = "admin@heroes-fc.com",
            Username = "admin@heroes-fc.com",
            Position = "Administrador General",
            HasCredentials = true,
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            IsActive = true,
            CanMarkOwnAttendance = false,
            HasMobileAccess = true
        };

        _context.Personas.Add(admin);

        var personaRole = PersonaRole.Create(admin.PersonaId, adminRole.RoleId, "SEED", 80);
        _context.PersonaRoles.Add(personaRole);

        await _context.SaveChangesAsync(cancellationToken);
        return admin;
    }

    private async Task<Persona> CreateDirectorAsync(Guid tenantId, Guid? groupId, string firstName, string lastName, string email, CancellationToken cancellationToken)
    {
        var directorRole = await _context.Roles.FirstAsync(r => r.RoleKey == "DIRECTOR", cancellationToken);
        var passwordSalt = GeneratePasswordSalt();
        var passwordHash = HashPassword("Admin123!", passwordSalt);

        var director = new Persona
        {
            PersonaId = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = groupId,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Username = email,
            Position = "Director",
            HasCredentials = true,
            PasswordHash = passwordHash,
            PasswordSalt = passwordSalt,
            IsActive = true,
            CanMarkOwnAttendance = true,
            HasMobileAccess = true
        };

        _context.Personas.Add(director);

        var personaRole = PersonaRole.Create(director.PersonaId, directorRole.RoleId, "SEED", 60);
        _context.PersonaRoles.Add(personaRole);

        await _context.SaveChangesAsync(cancellationToken);
        return director;
    }

    private async Task CreateMarvelHeroesAsync(Guid tenantId, Guid groupId, Dictionary<string, EmployeeCategory> categories, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando superheroes de Marvel...");

        var workerRole = await _context.Roles.FirstAsync(r => r.RoleKey == "WORKER", cancellationToken);

        var heroes = new[]
        {
            ("Tony", "Stark", "Iron Man", "STAR", "Ingeniero"),
            ("Steve", "Rogers", "Capitan America", "LEAD", "Lider de Equipo"),
            ("Thor", "Odinson", "Thor", "STAR", "Dios del Trueno"),
            ("Bruce", "Banner", "Hulk", "SR", "Cientifico"),
            ("Natasha", "Romanoff", "Black Widow", "SR", "Espia"),
            ("Clint", "Barton", "Hawkeye", "SSR", "Arquero"),
            ("Wanda", "Maximoff", "Scarlet Witch", "SR", "Bruja"),
            ("Vision", "Syntezoid", "Vision", "SSR", "Androide"),
            ("Peter", "Parker", "Spider-Man", "JR", "Estudiante"),
            ("Scott", "Lang", "Ant-Man", "JR", "Ladron reformado"),
            ("Sam", "Wilson", "Falcon", "SSR", "Piloto"),
            ("Bucky", "Barnes", "Winter Soldier", "SR", "Soldado"),
        };

        foreach (var (firstName, lastName, alias, categoryCode, position) in heroes)
        {
            var category = categories[categoryCode];
            var persona = new Persona
            {
                PersonaId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = groupId,
                FirstName = firstName,
                LastName = lastName,
                Email = $"{firstName.ToLower()}.{lastName.ToLower()}@avengers.com",
                Position = position,
                Department = alias,
                EmployeeCategoryId = category.EmployeeCategoryId,
                HasCredentials = false,
                IsActive = true,
                CanMarkOwnAttendance = true,
                HasMobileAccess = true,
                EnrollmentStatus = EnrollmentStatus.Pending
            };

            _context.Personas.Add(persona);

            var personaRole = PersonaRole.Create(persona.PersonaId, workerRole.RoleId, "SEED", 20);
            _context.PersonaRoles.Add(personaRole);
        }

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Creados {Count} superheroes", heroes.Length);
    }

    private async Task CreateFootballersAsync(Guid tenantId, Guid groupId, Dictionary<string, EmployeeCategory> categories, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando futbolistas...");

        var workerRole = await _context.Roles.FirstAsync(r => r.RoleKey == "WORKER", cancellationToken);

        var players = new[]
        {
            ("Lionel", "Messi", "10", "STAR", "Delantero"),
            ("Emiliano", "Martinez", "23", "STAR", "Arquero"),
            ("Angel", "Di Maria", "11", "SR", "Extremo"),
            ("Julian", "Alvarez", "9", "SSR", "Delantero"),
            ("Rodrigo", "De Paul", "7", "SR", "Mediocampista"),
            ("Enzo", "Fernandez", "24", "SSR", "Mediocampista"),
            ("Alexis", "Mac Allister", "20", "SSR", "Mediocampista"),
            ("Nicolas", "Otamendi", "19", "SR", "Defensor"),
            ("Cristian", "Romero", "13", "SR", "Defensor"),
            ("Nicolas", "Tagliafico", "3", "SSR", "Defensor"),
            ("Nahuel", "Molina", "26", "JR", "Defensor"),
            ("Lautaro", "Martinez", "22", "SR", "Delantero"),
            ("Leandro", "Paredes", "5", "SSR", "Mediocampista"),
            ("Gonzalo", "Montiel", "4", "JR", "Defensor"),
            ("German", "Pezzella", "6", "JR", "Defensor"),
        };

        foreach (var (firstName, lastName, number, categoryCode, position) in players)
        {
            var category = categories[categoryCode];
            var persona = new Persona
            {
                PersonaId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = groupId,
                FirstName = firstName,
                LastName = lastName,
                Email = $"{firstName.ToLower()}.{lastName.ToLower()}@seleccion.com.ar",
                Position = position,
                EmployeeNumber = number,
                Department = $"Camiseta #{number}",
                EmployeeCategoryId = category.EmployeeCategoryId,
                HasCredentials = false,
                IsActive = true,
                CanMarkOwnAttendance = true,
                HasMobileAccess = true,
                EnrollmentStatus = EnrollmentStatus.Pending
            };

            _context.Personas.Add(persona);

            var personaRole = PersonaRole.Create(persona.PersonaId, workerRole.RoleId, "SEED", 20);
            _context.PersonaRoles.Add(personaRole);
        }

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Creados {Count} futbolistas", players.Length);
    }

    private async Task CreateHourlyRatesAsync(
        Guid tenantId,
        Guid marvelGroupId,
        Guid footballGroupId,
        Dictionary<string, EmployeeCategory> categories,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando tarifas por hora...");

        var today = DateOnly.FromDateTime(DateTime.Today);

        var rates = new List<HourlyRate>
        {
            // Tarifas por Categoria (aplican a todo el tenant)
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["JR"].EmployeeCategoryId,
                RateType = RateType.Regular,
                RatePerHour = 1500m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Junior"
            },
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["SSR"].EmployeeCategoryId,
                RateType = RateType.Regular,
                RatePerHour = 2500m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Semi-Senior"
            },
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["SR"].EmployeeCategoryId,
                RateType = RateType.Regular,
                RatePerHour = 4000m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Senior"
            },
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["LEAD"].EmployeeCategoryId,
                RateType = RateType.Regular,
                RatePerHour = 5500m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Lead"
            },
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["STAR"].EmployeeCategoryId,
                RateType = RateType.Regular,
                RatePerHour = 8000m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Estrella"
            },

            // Tarifas por Grupo (override del tenant)
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = marvelGroupId,
                RateType = RateType.Regular,
                RatePerHour = 3000m,
                Currency = "USD",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa base Avengers (USD)"
            },
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = footballGroupId,
                RateType = RateType.Regular,
                RatePerHour = 50000m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa base Seleccion Argentina"
            },

            // Tarifas de horas extras por categoria
            new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = tenantId,
                EmployeeCategoryId = categories["STAR"].EmployeeCategoryId,
                RateType = RateType.Overtime,
                RatePerHour = 12000m,
                Currency = "ARS",
                EffectiveFrom = today.AddDays(-30),
                IsActive = true,
                Description = "Tarifa Horas Extra Estrella (50% mas)"
            }
        };

        _context.HourlyRates.AddRange(rates);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Creadas {Count} tarifas por hora", rates.Count);
    }

    private async Task<Dictionary<string, ShiftTemplate>> CreateShiftTemplatesAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando turnos...");

        var shifts = new[]
        {
            new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Turno Mañana",
                Code = "MAT",
                StartTime = new TimeOnly(8, 0),
                EndTime = new TimeOnly(16, 0),
                ExitToleranceMinutes = 15,
                EntryToleranceMinutes = 30,
                BreakMinutes = 60,
                IsFlexible = false,
                IsActive = true,
                Color = "#4CAF50",
                Description = "Turno matutino estándar 8:00-16:00"
            },
            new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Turno Tarde",
                Code = "TAR",
                StartTime = new TimeOnly(14, 0),
                EndTime = new TimeOnly(22, 0),
                ExitToleranceMinutes = 15,
                EntryToleranceMinutes = 30,
                BreakMinutes = 60,
                IsFlexible = false,
                IsActive = true,
                Color = "#FF9800",
                Description = "Turno vespertino 14:00-22:00"
            },
            new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Turno Partido",
                Code = "MATCH",
                StartTime = new TimeOnly(18, 0),
                EndTime = new TimeOnly(22, 0),
                ExitToleranceMinutes = 30,
                EntryToleranceMinutes = 60,
                BreakMinutes = 15,
                IsFlexible = true,
                IsActive = true,
                Color = "#2196F3",
                Description = "Turno para días de partido"
            },
            new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Entrenamiento",
                Code = "TRAIN",
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(13, 0),
                ExitToleranceMinutes = 10,
                EntryToleranceMinutes = 30,
                BreakMinutes = 15,
                IsFlexible = false,
                IsActive = true,
                Color = "#9C27B0",
                Description = "Sesión de entrenamiento"
            }
        };

        _context.ShiftTemplates.AddRange(shifts);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Creados {Count} turnos", shifts.Length);

        return shifts.ToDictionary(s => s.Code, s => s);
    }

    private async Task<Dictionary<string, Device>> CreateDevicesAsync(
        Guid tenantId,
        Guid marvelGroupId,
        Guid footballGroupId,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando dispositivos de prueba...");

        var devices = new[]
        {
            new Device
            {
                DeviceId = Guid.NewGuid(),
                TenantId = tenantId,
                PhysicalDeviceId = "TABLET-AVENGERS-001",
                Name = "Tablet Avengers Tower",
                Description = "Dispositivo principal Torre Avengers",
                DeviceType = "TABLET",
                IsActive = true,
                RequiresBiometric = false,
                SupportsOffline = true,
                Platform = "Android",
                Model = "Samsung Galaxy Tab S8",
                IsApproved = true,
                LastSeen = DateTime.UtcNow
            },
            new Device
            {
                DeviceId = Guid.NewGuid(),
                TenantId = tenantId,
                PhysicalDeviceId = "TABLET-SELECCION-001",
                Name = "Tablet Complejo AFA",
                Description = "Dispositivo principal predio de Ezeiza",
                DeviceType = "TABLET",
                IsActive = true,
                RequiresBiometric = false,
                SupportsOffline = true,
                Platform = "iOS",
                Model = "iPad Pro 12.9",
                IsApproved = true,
                LastSeen = DateTime.UtcNow
            },
            new Device
            {
                DeviceId = Guid.NewGuid(),
                TenantId = tenantId,
                PhysicalDeviceId = "KIOSK-HEROES-001",
                Name = "Kiosko Entrada Principal",
                Description = "Kiosko biométrico entrada",
                DeviceType = "KIOSK",
                IsActive = true,
                RequiresBiometric = true,
                SupportsOffline = false,
                Platform = "Linux",
                Model = "Custom Biometric Kiosk",
                IsApproved = true,
                LastSeen = DateTime.UtcNow
            }
        };

        _context.Devices.AddRange(devices);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Creados {Count} dispositivos", devices.Length);

        return devices.ToDictionary(d => d.PhysicalDeviceId, d => d);
    }

    private async Task CreateScheduleAssignmentsAsync(
        Guid tenantId,
        Guid marvelGroupId,
        Guid footballGroupId,
        Dictionary<string, ShiftTemplate> shifts,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando asignaciones de turnos...");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var assignments = new List<ScheduleAssignment>();

        // Avengers: Turno Mañana de Lunes a Viernes
        var workDays = new[] { WorkDayOfWeek.Monday, WorkDayOfWeek.Tuesday, WorkDayOfWeek.Wednesday, WorkDayOfWeek.Thursday, WorkDayOfWeek.Friday };
        foreach (var day in workDays)
        {
            assignments.Add(new ScheduleAssignment
            {
                ScheduleAssignmentId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = marvelGroupId,
                ShiftTemplateId = shifts["MAT"].ShiftTemplateId,
                DayOfWeek = day,
                EffectiveFrom = today.AddDays(-60),
                Priority = 100,
                IsActive = true
            });
        }

        // Selección: Entrenamiento de Lunes a Viernes
        foreach (var day in workDays)
        {
            assignments.Add(new ScheduleAssignment
            {
                ScheduleAssignmentId = Guid.NewGuid(),
                TenantId = tenantId,
                GroupId = footballGroupId,
                ShiftTemplateId = shifts["TRAIN"].ShiftTemplateId,
                DayOfWeek = day,
                EffectiveFrom = today.AddDays(-60),
                Priority = 100,
                IsActive = true
            });
        }

        // Selección: Partidos los Sábados
        assignments.Add(new ScheduleAssignment
        {
            ScheduleAssignmentId = Guid.NewGuid(),
            TenantId = tenantId,
            GroupId = footballGroupId,
            ShiftTemplateId = shifts["MATCH"].ShiftTemplateId,
            DayOfWeek = WorkDayOfWeek.Saturday,
            EffectiveFrom = today.AddDays(-60),
            Priority = 100,
            IsActive = true
        });

        _context.ScheduleAssignments.AddRange(assignments);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Creadas {Count} asignaciones de turno", assignments.Count);
    }

    private async Task CreateAttendancesAsync(
        Guid tenantId,
        Guid marvelGroupId,
        Guid footballGroupId,
        Dictionary<string, Device> devices,
        Dictionary<string, ShiftTemplate> shifts,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creando asistencias de los últimos 30 días...");

        // Obtener todas las personas del tenant (excepto admin sin grupo)
        var personas = await _context.Personas
            .Where(p => p.TenantId == tenantId && p.GroupId != null)
            .ToListAsync(cancellationToken);

        // Obtener el modo SELF_SERVICE
        var selfServiceMode = await _context.Modes
            .FirstOrDefaultAsync(m => m.ModeKey == "SELF_SERVICE", cancellationToken);
        var modeId = selfServiceMode?.ModeId ?? 1;

        var random = new Random(42); // Seed fijo para reproducibilidad
        var today = DateTime.Today;
        var attendances = new List<Attendance>();
        var dailySummaries = new List<DailyAttendanceSummary>();

        // Generar asistencias para los últimos 30 días
        for (int daysAgo = 30; daysAgo >= 0; daysAgo--)
        {
            var workDate = today.AddDays(-daysAgo);
            var dayOfWeek = workDate.DayOfWeek;

            // Saltar domingos
            if (dayOfWeek == DayOfWeek.Sunday) continue;

            foreach (var persona in personas)
            {
                var isMarvel = persona.GroupId == marvelGroupId;
                var isFootball = persona.GroupId == footballGroupId;

                // Determinar si trabaja este día
                bool shouldWork = false;
                ShiftTemplate? applicableShift = null;
                string deviceId;

                if (isMarvel && dayOfWeek != DayOfWeek.Saturday)
                {
                    shouldWork = true;
                    applicableShift = shifts["MAT"];
                    deviceId = "TABLET-AVENGERS-001";
                }
                else if (isFootball)
                {
                    if (dayOfWeek == DayOfWeek.Saturday)
                    {
                        shouldWork = true;
                        applicableShift = shifts["MATCH"];
                        deviceId = "TABLET-SELECCION-001";
                    }
                    else if (dayOfWeek != DayOfWeek.Saturday)
                    {
                        shouldWork = true;
                        applicableShift = shifts["TRAIN"];
                        deviceId = "TABLET-SELECCION-001";
                    }
                    else
                    {
                        continue;
                    }
                }
                else
                {
                    continue;
                }

                if (!shouldWork || applicableShift == null) continue;

                // Simular ausencias aleatorias (5% de probabilidad)
                if (random.NextDouble() < 0.05)
                {
                    // Crear resumen de ausencia
                    dailySummaries.Add(new DailyAttendanceSummary
                    {
                        DailyAttendanceSummaryId = Guid.NewGuid(),
                        TenantId = tenantId,
                        PersonaId = persona.PersonaId,
                        WorkDate = DateOnly.FromDateTime(workDate),
                        ResolvedShiftTemplateId = applicableShift.ShiftTemplateId,
                        ExpectedStartTime = applicableShift.StartTime,
                        ExpectedEndTime = applicableShift.EndTime,
                        IsScheduledToWork = true,
                        SnapshotExitToleranceMinutes = applicableShift.ExitToleranceMinutes,
                        SnapshotEntryToleranceMinutes = applicableShift.EntryToleranceMinutes,
                        SnapshotBreakMinutes = applicableShift.BreakMinutes,
                        SnapshotRateMultiplier = applicableShift.RateMultiplier,
                        SnapshotIsFlexible = applicableShift.IsFlexible,
                        SnapshotMinHoursRequired = applicableShift.MinHoursRequired ?? 0m,
                        SnapshotCrossesMidnight = applicableShift.EndTime < applicableShift.StartTime,
                        WasAbsent = true,
                        WasOnTime = false,
                        WasLate = false,
                        MinutesWorked = 0,
                        ResolutionSource = "SEED"
                    });
                    continue;
                }

                // Simular variación en hora de entrada (-10 a +20 minutos)
                var lateMinutes = random.Next(-10, 21);
                var checkInTime = workDate
                    .AddHours(applicableShift.StartTime.Hour)
                    .AddMinutes(applicableShift.StartTime.Minute + lateMinutes);

                // Simular variación en hora de salida (-15 a +30 minutos)
                var earlyLeaveMinutes = random.Next(-15, 31);
                var checkOutTime = workDate
                    .AddHours(applicableShift.EndTime.Hour)
                    .AddMinutes(applicableShift.EndTime.Minute + earlyLeaveMinutes);

                // Crear Check-In
                var checkIn = new Attendance
                {
                    AttendanceId = Guid.NewGuid(),
                    ClientGeneratedId = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonaId = persona.PersonaId,
                    GroupId = persona.GroupId!.Value,
                    PhysicalDeviceId = deviceId,
                    ModeId = modeId,
                    AttendanceType = AttendanceType.CheckIn,
                    Status = AttendanceStatus.Synced,
                    AuthenticationMethod = AuthenticationMethod.Code,
                    Timestamp = checkInTime,
                    GeoLat = -34.6037m + (decimal)(random.NextDouble() * 0.01 - 0.005),
                    GeoLng = -58.3816m + (decimal)(random.NextDouble() * 0.01 - 0.005),
                    GeoAccuracy = 10 + (decimal)(random.NextDouble() * 20),
                    IsGeoValid = true,
                    GeoRadiusUsed = 100,
                    GeoDistanceMeters = (decimal)(random.NextDouble() * 50),
                    // Null, como en produccion: un demo que muestra "verificado 0.97" ensena
                    // una capacidad que el producto no tiene.
                    BiometricConfidence = null,
                    BiometricThresholdUsed = null,
                    BiometricPassed = null,
                    SyncedAt = checkInTime.AddSeconds(random.Next(1, 30)),
                    RequiresApproval = false
                };

                // Crear Check-Out
                var checkOut = new Attendance
                {
                    AttendanceId = Guid.NewGuid(),
                    ClientGeneratedId = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonaId = persona.PersonaId,
                    GroupId = persona.GroupId!.Value,
                    PhysicalDeviceId = deviceId,
                    ModeId = modeId,
                    AttendanceType = AttendanceType.CheckOut,
                    Status = AttendanceStatus.Synced,
                    AuthenticationMethod = AuthenticationMethod.Code,
                    Timestamp = checkOutTime,
                    GeoLat = -34.6037m + (decimal)(random.NextDouble() * 0.01 - 0.005),
                    GeoLng = -58.3816m + (decimal)(random.NextDouble() * 0.01 - 0.005),
                    GeoAccuracy = 10 + (decimal)(random.NextDouble() * 20),
                    IsGeoValid = true,
                    GeoRadiusUsed = 100,
                    GeoDistanceMeters = (decimal)(random.NextDouble() * 50),
                    // Null, como en produccion: un demo que muestra "verificado 0.97" ensena
                    // una capacidad que el producto no tiene.
                    BiometricConfidence = null,
                    BiometricThresholdUsed = null,
                    BiometricPassed = null,
                    SyncedAt = checkOutTime.AddSeconds(random.Next(1, 30)),
                    RequiresApproval = false
                };

                attendances.Add(checkIn);
                attendances.Add(checkOut);

                // Calcular métricas
                var actualMinutesWorked = (int)(checkOutTime - checkInTime).TotalMinutes;
                var netMinutesWorked = Math.Max(0, actualMinutesWorked - applicableShift.BreakMinutes);
                var wasLate = lateMinutes > applicableShift.ExitToleranceMinutes;
                var wasOnTime = lateMinutes <= applicableShift.ExitToleranceMinutes;

                // Crear resumen diario
                dailySummaries.Add(new DailyAttendanceSummary
                {
                    DailyAttendanceSummaryId = Guid.NewGuid(),
                    TenantId = tenantId,
                    PersonaId = persona.PersonaId,
                    WorkDate = DateOnly.FromDateTime(workDate),
                    ResolvedShiftTemplateId = applicableShift.ShiftTemplateId,
                    ExpectedStartTime = applicableShift.StartTime,
                    ExpectedEndTime = applicableShift.EndTime,
                    IsScheduledToWork = true,
                    SnapshotExitToleranceMinutes = applicableShift.ExitToleranceMinutes,
                    SnapshotEntryToleranceMinutes = applicableShift.EntryToleranceMinutes,
                    SnapshotBreakMinutes = applicableShift.BreakMinutes,
                    SnapshotRateMultiplier = applicableShift.RateMultiplier,
                    SnapshotIsFlexible = applicableShift.IsFlexible,
                    SnapshotMinHoursRequired = applicableShift.MinHoursRequired ?? 0m,
                    SnapshotCrossesMidnight = applicableShift.EndTime < applicableShift.StartTime,
                    ActualStartTime = TimeOnly.FromDateTime(checkInTime),
                    ActualEndTime = TimeOnly.FromDateTime(checkOutTime),
                    MinutesWorked = netMinutesWorked,
                    MinutesLate = Math.Max(0, lateMinutes),
                    MinutesEarly = Math.Max(0, -lateMinutes),
                    MinutesOvertime = Math.Max(0, earlyLeaveMinutes),
                    WasAbsent = false,
                    WasOnTime = wasOnTime,
                    WasLate = wasLate,
                    WasExcused = false,
                    ResolutionSource = "SEED"
                });
            }
        }

        // Guardar en lotes para mejor performance
        const int batchSize = 500;
        for (int i = 0; i < attendances.Count; i += batchSize)
        {
            var batch = attendances.Skip(i).Take(batchSize);
            _context.Attendances.AddRange(batch);
            await _context.SaveChangesAsync(cancellationToken);
        }

        for (int i = 0; i < dailySummaries.Count; i += batchSize)
        {
            var batch = dailySummaries.Skip(i).Take(batchSize);
            _context.DailyAttendanceSummaries.AddRange(batch);
            await _context.SaveChangesAsync(cancellationToken);
        }

        _logger.LogInformation("Creadas {AttCount} asistencias y {SumCount} resúmenes diarios",
            attendances.Count, dailySummaries.Count);
    }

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
