using System.Security.Claims;
using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Web.Services;

public class CurrentUser(
    IHttpContextAccessor httpContextAccessor) : IUser
{
    public string? PersonaId => httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
    public string? Email => httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Email);
    public string? Name => httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Name);
}
