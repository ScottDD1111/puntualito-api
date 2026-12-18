using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Personas.Dtos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Personas.Commands.LoginPersona;

public class LoginPersonaCommandHandler : IRequestHandler<LoginPersonaCommand, PersonaLoginResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IJwtService _jwtService;
    private readonly IAppLogger _logger;
    private readonly IFirmaDeFotos _firma;

    public LoginPersonaCommandHandler(
        IApplicationDbContext context,
        IJwtService jwtService,
        IAppLogger logger,
        IFirmaDeFotos firma)
    {
        _context = context;
        _jwtService = jwtService;
        _logger = logger;
        _firma = firma;
    }

    public async Task<PersonaLoginResultDto> Handle(LoginPersonaCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Login attempt for email: {Email}", typeof(LoginPersonaCommandHandler), request.Email);

            // 1. Find persona.
            //
            // La activacion por codigo entra por PersonaYaVerificada: ya identifico a la
            // persona con codigo + documento, y no busca por email porque justamente el
            // caso que resuelve es el de quien NO tiene mail.
            var consulta = _context.Personas
                .Include(p => p.Tenant)
                .Include(p => p.Group)
                    .ThenInclude(g => g!.Mode)
                .Include(p => p.PersonaRoles.Where(pr => pr.IsActive))
                    .ThenInclude(pr => pr.Role);

            var persona = request.PersonaYaVerificada is Guid yaVerificada
                ? await consulta.FirstOrDefaultAsync(p => p.PersonaId == yaVerificada && p.IsActive, cancellationToken)
                : await consulta.FirstOrDefaultAsync(p => p.Email == request.Email && p.HasCredentials, cancellationToken);

            if (persona == null)
            {
                _logger.LogWarning("Login failed: persona not found for email {Email}", typeof(LoginPersonaCommandHandler), request.Email);
                return new PersonaLoginResultDto
                {
                    Success = false,
                    ErrorMessage = "Credenciales inválidas"
                };
            }

            // 2. Check if persona is active
            if (!persona.IsActive)
            {
                _logger.LogWarning("Login failed: persona inactive for email {Email}", typeof(LoginPersonaCommandHandler), request.Email);
                return new PersonaLoginResultDto
                {
                    Success = false,
                    ErrorMessage = "Usuario desactivado"
                };
            }

            // 3. Verify password.
            //
            // Se saltea SOLO cuando la persona ya fue identificada por el flujo de
            // activacion (codigo + documento). Ese camino es el que resuelve el caso de
            // quien no tiene mail ni contrasena: exigirle una aca haria imposible entrar.
            if (request.PersonaYaVerificada is null)
            {
            if (string.IsNullOrEmpty(persona.PasswordHash) || string.IsNullOrEmpty(persona.PasswordSalt))
            {
                _logger.LogWarning("Login failed: no password set for email {Email}", typeof(LoginPersonaCommandHandler), request.Email);
                return new PersonaLoginResultDto
                {
                    Success = false,
                    ErrorMessage = "Credenciales inválidas"
                };
            }

            if (!VerifyPassword(request.Password, persona.PasswordHash, persona.PasswordSalt))
            {
                _logger.LogWarning("Login failed: invalid password for email {Email}", typeof(LoginPersonaCommandHandler), request.Email);
                return new PersonaLoginResultDto
                {
                    Success = false,
                    ErrorMessage = "Credenciales inválidas"
                };
            }
            }

            // 4. Get active roles
            var activeRoles = persona.PersonaRoles
                .Where(pr => pr.IsActive && !pr.IsExpired() && pr.Role != null)
                .OrderBy(pr => pr.Priority)
                .ToList();

            if (!activeRoles.Any())
            {
                _logger.LogWarning("Login failed: no active roles for email {Email}", typeof(LoginPersonaCommandHandler), request.Email);
                return new PersonaLoginResultDto
                {
                    Success = false,
                    ErrorMessage = "Usuario sin roles activos"
                };
            }

            var primaryRole = activeRoles.First();

            // 5. Get assigned groups (for directors/leaders)
            var assignedGroups = new List<AssignedGroupDto>();
            if (activeRoles.Any(pr => pr.Role?.RoleKey is "DIRECTOR" or "ADMIN" or "LEADER"))
            {
                // Groups where this persona is director
                var directedGroups = await _context.Groups
                    .Include(g => g.Mode)
                    .Where(g => g.DirectorPersonaId == persona.PersonaId && g.IsActive)
                    .Select(g => new AssignedGroupDto
                    {
                        GroupId = g.GroupId,
                        GroupName = g.Name,
                        ModeKey = g.Mode != null ? g.Mode.ModeKey : null,
                        ModeName = g.Mode != null ? g.Mode.Name : null,
                        AssignmentType = "DIRECTOR",
                        MemberCount = g.Members.Count(m => m.IsActive),
                        IsActive = g.IsActive
                    })
                    .ToListAsync(cancellationToken);

                assignedGroups.AddRange(directedGroups);

                // Groups where this persona is leader
                var ledGroups = await _context.Groups
                    .Include(g => g.Mode)
                    .Where(g => g.LeaderPersonaId == persona.PersonaId && g.IsActive)
                    .Select(g => new AssignedGroupDto
                    {
                        GroupId = g.GroupId,
                        GroupName = g.Name,
                        ModeKey = g.Mode != null ? g.Mode.ModeKey : null,
                        ModeName = g.Mode != null ? g.Mode.Name : null,
                        AssignmentType = "LEADER",
                        MemberCount = g.Members.Count(m => m.IsActive),
                        IsActive = g.IsActive
                    })
                    .ToListAsync(cancellationToken);

                assignedGroups.AddRange(ledGroups);
            }

            // 6. Get all active locations from GroupLocation
            DefaultLocationDto? defaultLocation = null;
            var groupLocationDtos = new List<GroupLocationLoginDto>();
            if (persona.GroupId.HasValue)
            {
                var groupLocations = await _context.GroupLocations
                    .Where(gl => gl.GroupId == persona.GroupId && gl.IsActive)
                    .ToListAsync(cancellationToken);

                groupLocationDtos = groupLocations.Select(gl => new GroupLocationLoginDto
                {
                    LocationId = gl.LocationId,
                    Name = gl.Name,
                    Latitude = (double)gl.Latitude,
                    Longitude = (double)gl.Longitude,
                    RadiusMeters = gl.RadiusMeters,
                    IsDefault = gl.IsDefault
                }).ToList();

                // Keep DefaultLocation for backward compatibility
                var defaultLoc = groupLocations.FirstOrDefault(gl => gl.IsDefault);
                if (defaultLoc != null)
                {
                    defaultLocation = new DefaultLocationDto
                    {
                        Latitude = (double)defaultLoc.Latitude,
                        Longitude = (double)defaultLoc.Longitude,
                        RadiusMeters = defaultLoc.RadiusMeters
                    };
                }

                // Si el grupo no tiene sede propia, hereda la de la empresa. Es la regla del
                // modelo: GroupLocations es la excepcion. Sin esto, el celular de alguien de un
                // grupo recien creado bajaria la lista vacia y no podria fichar, aunque la
                // empresa SI tenga su area definida.
                if (groupLocationDtos.Count == 0 && persona.TenantId.HasValue)
                {
                    var empresa = await _context.Tenants
                        .Where(t => t.TenantId == persona.TenantId.Value)
                        .Select(t => new { t.Latitude, t.Longitude, t.RadiusMeters })
                        .FirstOrDefaultAsync(cancellationToken);

                    if (empresa?.Latitude is not null && empresa.Longitude is not null)
                    {
                        var radioDeLaEmpresa = empresa.RadiusMeters ?? 500;

                        groupLocationDtos.Add(new GroupLocationLoginDto
                        {
                            LocationId = Guid.Empty,   // sintetica: no existe como fila
                            Name = "Ubicacion de la empresa",
                            Latitude = (double)empresa.Latitude.Value,
                            Longitude = (double)empresa.Longitude.Value,
                            RadiusMeters = radioDeLaEmpresa,
                            IsDefault = true
                        });

                        defaultLocation = new DefaultLocationDto
                        {
                            Latitude = (double)empresa.Latitude.Value,
                            Longitude = (double)empresa.Longitude.Value,
                            RadiusMeters = radioDeLaEmpresa
                        };
                    }
                }

                _logger.LogInformation("Found {Count} locations for group {GroupId}",
                    typeof(LoginPersonaCommandHandler), groupLocationDtos.Count, persona.GroupId);
            }

            // 7. Get schedule assignments for attendance validation
            var scheduleAssignments = await GetScheduleAssignmentsAsync(
                persona.PersonaId,
                persona.GroupId,
                cancellationToken);

            // 8. Check device binding status
            var deviceStatus = "NONE";
            if (!string.IsNullOrEmpty(request.PhysicalDeviceId))
            {
                var assignedDevice = await _context.Devices
                    .FirstOrDefaultAsync(d => d.AssignedPersonaId == persona.PersonaId && d.IsActive, cancellationToken);

                if (assignedDevice == null)
                {
                    deviceStatus = "NONE";
                    _logger.LogInformation("No device registered for persona {PersonaId}", typeof(LoginPersonaCommandHandler), persona.PersonaId);
                }
                else if (assignedDevice.PhysicalDeviceId == request.PhysicalDeviceId)
                {
                    deviceStatus = "MATCH";
                    assignedDevice.LastSeen = DateTime.UtcNow;
                    _logger.LogInformation("Device match for persona {PersonaId}", typeof(LoginPersonaCommandHandler), persona.PersonaId);
                }
                else
                {
                    deviceStatus = "MISMATCH";
                    _logger.LogWarning("Device mismatch for persona {PersonaId}: registered={Registered}, current={Current}",
                        typeof(LoginPersonaCommandHandler), persona.PersonaId, assignedDevice.PhysicalDeviceId, request.PhysicalDeviceId);
                }
            }

            // 9. Generate JWT token using Persona-specific service
            var token = await _jwtService.CreateTokenForPersona(persona.PersonaId);
            var expiresAt = DateTime.UtcNow.AddHours(24);

            // 10. Update last login
            persona.LastLoginAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Login successful for persona: {PersonaId}", typeof(LoginPersonaCommandHandler), persona.PersonaId);

            return new PersonaLoginResultDto
            {
                Success = true,
                Token = token,
                ExpiresAt = expiresAt,
                Persona = new PersonaAuthDto
                {
                    PersonaId = persona.PersonaId,
                    TenantId = persona.TenantId,
                    TenantName = persona.Tenant?.Name,
                    TenantSlug = persona.Tenant?.TenantCode, // Use TenantCode as slug
                    FirstName = persona.FirstName,
                    LastName = persona.LastName,
                    FullName = $"{persona.FirstName} {persona.LastName}",
                    Email = persona.Email,
                    DocumentNumber = persona.DocumentNumber,
                    ProfilePhotoUrl = _firma.Firmar(persona.ProfilePhotoUrl),
                    ThumbnailUrl = _firma.Firmar(persona.ThumbnailUrl),
                    PrimaryRoleKey = primaryRole.Role?.RoleKey ?? string.Empty,
                    PrimaryRoleName = primaryRole.Role?.Name ?? string.Empty,
                    ActiveRoles = activeRoles.Select(pr => pr.Role?.RoleKey ?? string.Empty).Where(k => !string.IsNullOrEmpty(k)).ToList(),
                    GroupId = persona.GroupId,
                    GroupName = persona.Group?.Name,
                    GroupModeKey = persona.Group?.Mode?.ModeKey,
                    AssignedGroups = assignedGroups,
                    CanMarkOwnAttendance = persona.CanMarkOwnAttendance,
                    HasMobileAccess = persona.HasMobileAccess,
                    EnrollmentStatus = persona.EnrollmentStatus,
                    Locale = persona.Locale,
                    Timezone = persona.Timezone,
                    TenantTimezone = persona.Tenant?.Timezone,
                    TenantConfig = new TenantConfigDto
                    {
                        // RequiresFaceRecognition responde "se exige la cara para marcar?",
                        // que NO es lo mismo que "compro la feature". Hoy se calcula como
                        // el flag para no cambiar comportamiento; cuando exista una
                        // politica real de obligatoriedad pasa a ser flag && politica.
                        // El movil gatea UI y ruteo con Features.FacialRecognition, nunca
                        // con este campo. Ver seccion 4 del contrato.
                        RequiresFaceRecognition = persona.Tenant?.FacialRecognitionEnabled ?? false,
                        RequiresGeolocation = true,
                        AllowsOfflineMode = true,
                        MaxOfflineHours = 24,
                        DefaultLocation = defaultLocation,

                        // Siempre se emite, nunca null. Sin tenant (SUPER_ADMIN) van los
                        // defaults de v1.
                        Features = persona.Tenant is not null
                            ? TenantFeaturesDto.From(persona.Tenant)
                            : TenantFeaturesDto.V1Defaults()
                    },
                    ScheduleAssignments = scheduleAssignments,
                    GroupLocations = groupLocationDtos,
                    DeviceStatus = deviceStatus
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login for email: {Email}", typeof(LoginPersonaCommandHandler), request.Email);
            return new PersonaLoginResultDto
            {
                Success = false,
                ErrorMessage = "Error interno del sistema"
            };
        }
    }

    private async Task<List<MyScheduleAssignmentDto>> GetScheduleAssignmentsAsync(
        Guid personaId,
        Guid? groupId,
        CancellationToken cancellationToken)
    {
        var result = new List<MyScheduleAssignmentDto>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 1. Get individual assignments (persona-specific, currently effective)
        var individualAssignments = await _context.ScheduleAssignments
            .Include(sa => sa.ShiftTemplate)
            .Where(sa => sa.PersonaId == personaId
                         && sa.IsActive
                         && sa.EffectiveFrom <= today
                         && (sa.EffectiveTo == null || sa.EffectiveTo >= today))
            .ToListAsync(cancellationToken);

        foreach (var sa in individualAssignments)
        {
            if (sa.ShiftTemplate == null) continue;

            result.Add(new MyScheduleAssignmentDto
            {
                DayOfWeek = (int)sa.DayOfWeek,
                ShiftName = sa.ShiftTemplate.Name,
                ShiftCode = sa.ShiftTemplate.Code,
                StartTime = sa.ShiftTemplate.StartTime.ToTimeSpan(),
                EndTime = sa.ShiftTemplate.EndTime.ToTimeSpan(),
                Color = sa.ShiftTemplate.Color ?? "#4CAF50",
                IsGroupLevel = false,
                ShiftTemplateId = sa.ShiftTemplateId,
                BreakMinutes = sa.ShiftTemplate.BreakMinutes
            });
        }

        // 2. Get group assignments for days not covered by individual
        if (groupId.HasValue)
        {
            var coveredDays = result.Select(r => r.DayOfWeek).ToHashSet();  // Already int

            var groupAssignments = await _context.ScheduleAssignments
                .Include(sa => sa.ShiftTemplate)
                .Where(sa => sa.GroupId == groupId &&
                             sa.PersonaId == null &&
                             sa.IsActive &&
                             sa.EffectiveFrom <= today &&
                             (sa.EffectiveTo == null || sa.EffectiveTo >= today))
                .ToListAsync(cancellationToken);

            foreach (var sa in groupAssignments)
            {
                // Skip if individual assignment already covers this day
                if (coveredDays.Contains((int)sa.DayOfWeek)) continue;
                if (sa.ShiftTemplate == null) continue;

                result.Add(new MyScheduleAssignmentDto
                {
                    DayOfWeek = (int)sa.DayOfWeek,
                    ShiftName = sa.ShiftTemplate.Name,
                    ShiftCode = sa.ShiftTemplate.Code,
                    StartTime = sa.ShiftTemplate.StartTime.ToTimeSpan(),
                    EndTime = sa.ShiftTemplate.EndTime.ToTimeSpan(),
                    Color = sa.ShiftTemplate.Color ?? "#4CAF50",
                    IsGroupLevel = true,
                    ShiftTemplateId = sa.ShiftTemplateId,
                    BreakMinutes = sa.ShiftTemplate.BreakMinutes
                });
            }
        }

        return result.OrderBy(r => r.DayOfWeek).ToList();
    }

    private static bool VerifyPassword(string password, string hash, string salt)
    {
        // Use SHA256 to match the seeder's HashPassword method
        using var sha256 = SHA256.Create();
        var saltedPassword = password + salt;
        var bytes = Encoding.UTF8.GetBytes(saltedPassword);
        var computedHash = Convert.ToBase64String(sha256.ComputeHash(bytes));
        return computedHash == hash;
    }
}
