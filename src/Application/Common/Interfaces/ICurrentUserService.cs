// src/Application/Common/Interfaces/ICurrentUserService.cs
namespace CleanArchitecture.Application.Common.Interfaces;

public interface ICurrentUserService
{
    string? PersonaId { get; }
    string? UserName { get; }
    string? Email { get; }
    Guid? TenantId { get; }
    string? RoleKey { get; }
    int? RoleLevel { get; }
}
