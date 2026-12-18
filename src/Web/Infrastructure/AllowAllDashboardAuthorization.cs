using Hangfire.Dashboard;

namespace CleanArchitecture.Web.Infrastructure;

public class AllowAllDashboardAuthorization : IDashboardAuthorizationFilter
{
    public bool Authorize(DashboardContext context) => true;
}
