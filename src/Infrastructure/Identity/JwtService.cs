using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Settings;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CleanArchitecture.Infrastructure.Identity;

public class JwtService : IJwtService
{
    private readonly IApplicationDbContext _context;
    private readonly JwtSettings _jwtSettings;

    public JwtService(IApplicationDbContext context, IOptions<JwtSettings> jwtOptions)
    {
        _context = context;
        _jwtSettings = jwtOptions.Value;
    }

    private async Task<string> CreateTokenForUser(Persona user) // ⭐ async Task
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.PersonaId.ToString()),
            new Claim(ClaimTypes.Name, user.Username ?? string.Empty),
            new Claim(ClaimTypes.Email, user.Email ?? string.Empty)
        };

        // Agregar información del tenant
        if (user.TenantId.HasValue)
        {
            claims.Add(new Claim("TenantId", user.TenantId.Value.ToString()));

            if (user.Tenant != null)
            {
                claims.Add(new Claim("TenantCode", user.Tenant.TenantCode));
                claims.Add(new Claim("TenantName", user.Tenant.Name));
            }
        }
        else
        {
            claims.Add(new Claim("IsGlobalUser", "true"));
        }

        // Agregar roles del usuario (manejo básico)
        if (user.PersonaRoles != null && user.PersonaRoles.Any())
        {
            // CAMBIO: Tomar el rol con MENOR RoleLevel (mayor jerarquía) como rol principal
            var primaryRole = user.PersonaRoles
                .Where(ur => ur.IsActive && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow))
                .OrderBy(ur => ur.Role!.RoleLevel)  // <- CORREGIDO: Menor RoleLevel = mayor prioridad
                .FirstOrDefault();

            if (primaryRole != null)
            {
                claims.Add(new Claim(ClaimTypes.Role, primaryRole.Role!.RoleKey));
                claims.Add(new Claim("RoleKey", primaryRole.Role.RoleKey));
                claims.Add(new Claim("RoleName", primaryRole.Role.Name));
                claims.Add(new Claim("RoleLevel", primaryRole.Role.RoleLevel.ToString()));

                if (primaryRole.Role.RoleKey == "DIRECTOR")
                {
                    var directorGroup = await _context.Groups
                        .Where(g => g.DirectorPersonaId == user.PersonaId && g.IsActive && !g.Archived)
                        .FirstOrDefaultAsync();

                    if (directorGroup != null)
                    {
                        claims.Add(new Claim("GroupId", directorGroup.GroupId.ToString()));
                        claims.Add(new Claim("GroupName", directorGroup.Name));
                    }
                }
            }

            // Agregar todos los roles como claims separados
            foreach (var userRole in user.PersonaRoles.Where(ur => ur.IsActive && (ur.ExpiresAt == null || ur.ExpiresAt > DateTimeOffset.UtcNow)))
            {
                claims.Add(new Claim("UserRole", userRole.Role!.RoleKey));
            }
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // ========== PERSONA-BASED METHODS ==========

    public async Task<string> CreateTokenForPersona(Guid personaId)
    {
        var persona = await _context.Personas
            .Include(p => p.PersonaRoles.Where(pr => pr.IsActive))
                .ThenInclude(pr => pr.Role)
            .Include(p => p.Tenant)
            .Include(p => p.Group)
            .FirstOrDefaultAsync(p => p.PersonaId == personaId && p.IsActive && p.HasCredentials);

        if (persona == null)
            throw new UnauthorizedAccessException("Persona not found or does not have credentials");

        return await CreateTokenForPersonaInternal(persona);
    }

    private async Task<string> CreateTokenForPersonaInternal(Persona persona)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, persona.PersonaId.ToString()),
            new Claim(ClaimTypes.Name, persona.Username ?? persona.Email ?? persona.PersonaId.ToString()),
            new Claim(ClaimTypes.Email, persona.Email ?? string.Empty),
            new Claim("PersonaId", persona.PersonaId.ToString()),
            new Claim("FirstName", persona.FirstName),
            new Claim("LastName", persona.LastName),
            new Claim("FullName", $"{persona.FirstName} {persona.LastName}")
        };

        // Tenant information
        if (persona.TenantId.HasValue)
        {
            claims.Add(new Claim("TenantId", persona.TenantId.Value.ToString()));

            if (persona.Tenant != null)
            {
                claims.Add(new Claim("TenantCode", persona.Tenant.TenantCode));
                claims.Add(new Claim("TenantName", persona.Tenant.Name));
            }
        }
        else
        {
            claims.Add(new Claim("IsGlobalUser", "true"));
        }

        // Group information
        if (persona.GroupId.HasValue)
        {
            claims.Add(new Claim("GroupId", persona.GroupId.Value.ToString()));
            if (persona.Group != null)
            {
                claims.Add(new Claim("GroupName", persona.Group.Name));
            }
        }

        // Access control claims
        claims.Add(new Claim("CanMarkOwnAttendance", persona.CanMarkOwnAttendance.ToString().ToLower()));
        claims.Add(new Claim("HasMobileAccess", persona.HasMobileAccess.ToString().ToLower()));

        // Role claims
        if (persona.PersonaRoles != null && persona.PersonaRoles.Any())
        {
            // Primary role (highest priority = lowest Priority value)
            var primaryRole = persona.PersonaRoles
                .Where(pr => pr.IsActive && !pr.IsExpired())
                .OrderBy(pr => pr.Priority)
                .FirstOrDefault();

            if (primaryRole?.Role != null)
            {
                claims.Add(new Claim(ClaimTypes.Role, primaryRole.Role.RoleKey));
                claims.Add(new Claim("RoleKey", primaryRole.Role.RoleKey));
                claims.Add(new Claim("RoleName", primaryRole.Role.Name));
                claims.Add(new Claim("RoleLevel", primaryRole.Role.RoleLevel.ToString()));

                // Director-specific: add directed groups info
                if (primaryRole.Role.RoleKey == "DIRECTOR")
                {
                    var directorGroup = await _context.Groups
                        .Where(g => g.DirectorPersonaId == persona.PersonaId && g.IsActive && !g.Archived)
                        .FirstOrDefaultAsync();

                    if (directorGroup != null)
                    {
                        claims.Add(new Claim("DirectedGroupId", directorGroup.GroupId.ToString()));
                        claims.Add(new Claim("DirectedGroupName", directorGroup.Name));
                    }
                }

                // Leader-specific: add led groups info
                if (primaryRole.Role.RoleKey == "LEADER")
                {
                    var leaderGroup = await _context.Groups
                        .Where(g => g.LeaderPersonaId == persona.PersonaId && g.IsActive && !g.Archived)
                        .FirstOrDefaultAsync();

                    if (leaderGroup != null)
                    {
                        claims.Add(new Claim("LedGroupId", leaderGroup.GroupId.ToString()));
                        claims.Add(new Claim("LedGroupName", leaderGroup.Name));
                    }
                }
            }

            // All active roles
            foreach (var personaRole in persona.PersonaRoles.Where(pr => pr.IsActive && !pr.IsExpired()))
            {
                if (personaRole.Role != null)
                {
                    claims.Add(new Claim("PersonaRole", personaRole.Role.RoleKey));
                }
            }
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtSettings.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtSettings.Issuer,
            audience: _jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_jwtSettings.ExpiryMinutes),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
