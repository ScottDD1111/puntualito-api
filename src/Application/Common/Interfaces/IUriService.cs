using System.Security.Claims;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IUriService
{
    Uri Build(Dictionary<string, object> parameters, string path);
    ClaimsPrincipal ValidateToken(string token);
}
