// Web/Endpoints/Dashboard.cs
using CleanArchitecture.Application.Features.Dashboard.Dtos;
using CleanArchitecture.Application.Features.Dashboard.Queries.GetSuperAdminDashboard;
using CleanArchitecture.Application.Features.Dashboard.Queries.GetTenantDashboard;
using CleanArchitecture.Application.Features.Dashboard.Queries.GetDirectorDashboard;
using Microsoft.AspNetCore.Mvc;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Web.Endpoints;

public class Dashboard : EndpointGroupBase
{
    public override void Map(WebApplication app)
    {
        var authGroup = app.MapGroup(this).RequireAuthorization();

        authGroup.MapGet(GetSuperAdminDashboard, "/super-admin")
                 .MapGet(GetTenantDashboard, "/tenant");

        // Solo el dashboard de director va detras del flag: los otros dos son core.
        authGroup.MapGroup("")
                 .RequireFeature(TenantFeature.DirectorRole)
                 .MapGet(GetDirectorDashboard, "/director");
    }

    public async Task<SuperAdminDashboardDto> GetSuperAdminDashboard(
        ISender sender)
    {
        return await sender.Send(new GetSuperAdminDashboardQuery());
    }

    public async Task<TenantDashboardDto> GetTenantDashboard(
        ISender sender)
    {
        return await sender.Send(new GetTenantDashboardQuery());
    }

    public async Task<DirectorDashboardDto> GetDirectorDashboard(
        ISender sender,
        [FromQuery] Guid? groupId = null)
    {
        return await sender.Send(new GetDirectorDashboardQuery { GroupId = groupId });
    }
}
