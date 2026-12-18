using CleanArchitecture.Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Services;

public class TenantModeService : ITenantModeService
{
    private readonly IApplicationDbContext _context;
    private readonly IAppLogger _logger;

    public TenantModeService(IApplicationDbContext context, IAppLogger logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<string> GetPrimaryTenantModeAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var primaryMode = await _context.TenantModes
            .Where(tm => tm.TenantId == tenantId && tm.IsEnabled)
            .Include(tm => tm.Mode)
            .OrderBy(tm => tm.Priority)
            .Select(tm => tm.Mode.ModeKey)
            .FirstOrDefaultAsync(cancellationToken);

        var result = primaryMode ?? "SELF_SERVICE";

        _logger.LogInformation(
            "Primary mode for Tenant {TenantId}: {ModeKey}",
            typeof(TenantModeService),
            tenantId,
            result);

        return result;
    }

    public async Task<List<string>> GetEnabledTenantModesAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var modes = await _context.TenantModes
            .Where(tm => tm.TenantId == tenantId && tm.IsEnabled)
            .Include(tm => tm.Mode)
            .OrderBy(tm => tm.Priority)
            .Select(tm => tm.Mode.ModeKey)
            .ToListAsync(cancellationToken);

        return modes;
    }

    public async Task<bool> IsModeEnabledAsync(Guid tenantId, string modeKey, CancellationToken cancellationToken = default)
    {
        return await _context.TenantModes
            .Where(tm => tm.TenantId == tenantId && tm.IsEnabled)
            .Include(tm => tm.Mode)
            .AnyAsync(tm => tm.Mode.ModeKey == modeKey, cancellationToken);
    }

    public async Task<bool> ValidateEnrollmentMethodAsync(Guid tenantId, string enrollmentMethod, CancellationToken cancellationToken = default)
    {
        var primaryMode = await GetPrimaryTenantModeAsync(tenantId, cancellationToken);

        return primaryMode switch
        {
            "SELF_SERVICE" => enrollmentMethod == "SELF",
            "SUPERVISOR_ASSISTED" => enrollmentMethod == "SUPERVISOR",
            "KIOSK_MODE" => enrollmentMethod == "KIOSK",
            _ => true
        };
    }

    public async Task<bool> CanUploadPhotoOnCreateAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var primaryMode = await GetPrimaryTenantModeAsync(tenantId, cancellationToken);
        return primaryMode == "SUPERVISOR_ASSISTED";
    }

    public async Task<bool> RequiresSelfOnboardingAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        var primaryMode = await GetPrimaryTenantModeAsync(tenantId, cancellationToken);
        return primaryMode == "SELF_SERVICE";
    }
}
