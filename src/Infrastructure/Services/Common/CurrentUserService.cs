using System.Security.Claims;
using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.AspNetCore.Http;

namespace CleanArchitecture.Infrastructure.Services;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public string? PersonaId => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

    public string? UserName => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Name);

    public string? Email => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);

    public Guid? TenantId
    {
        get
        {
            var tenantIdClaim = _httpContextAccessor.HttpContext?.User?.FindFirstValue("TenantId");
            return !string.IsNullOrEmpty(tenantIdClaim) && Guid.TryParse(tenantIdClaim, out var tenantId) 
                ? tenantId 
                : null;
        }
    }

    public string? RoleKey => _httpContextAccessor.HttpContext?.User?.FindFirstValue("RoleKey");

    public int? RoleLevel
    {
        get
        {
            var roleLevelClaim = _httpContextAccessor.HttpContext?.User?.FindFirstValue("RoleLevel");
            return !string.IsNullOrEmpty(roleLevelClaim) && int.TryParse(roleLevelClaim, out var roleLevel) 
                ? roleLevel 
                : null;
        }
    }
}
