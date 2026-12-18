using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Tenants.Dtos;
using CleanArchitecture.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Features.Tenants.Commands.UpdateTenant;

public record UpdateTenantCommand : IRequest
{
    public Guid TenantId { get; init; }
    public required UpdateTenantDto Data { get; init; }
}
