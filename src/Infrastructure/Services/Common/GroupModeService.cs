using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CleanArchitecture.Infrastructure.Services;

/// <summary>
/// Implementación del servicio de gestión de modos por grupo
/// </summary>
public class GroupModeService : IGroupModeService
{
    private readonly IApplicationDbContext _context;
    private readonly ILogger<GroupModeService> _logger;

    // Constantes para los modos del sistema
    private const string SELF_SERVICE = "SELF_SERVICE";
    private const string SUPERVISOR_ASSISTED = "SUPERVISOR_ASSISTED";

    public GroupModeService(
        IApplicationDbContext context,
        ILogger<GroupModeService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<string>> GetEnabledTenantModesAsync(Guid tenantId, CancellationToken cancellationToken = default)
    {
        try
        {
            var enabledModes = await _context.TenantModes
                .Where(tm => tm.TenantId == tenantId && tm.IsEnabled)
                .Join(_context.Modes,
                    tm => tm.ModeId,
                    m => m.ModeId,
                    (tm, m) => m.ModeKey)
                .Where(modeKey => !string.IsNullOrEmpty(modeKey))
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Found {Count} enabled modes for tenant {TenantId}: {Modes}",
                enabledModes.Count, tenantId, string.Join(", ", enabledModes));

            return enabledModes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting enabled modes for tenant {TenantId}", tenantId);
            throw;
        }
    }

    public async Task<string?> GetGroupModeAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            var group = await _context.Groups
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.GroupId == groupId, cancellationToken);

            var modeKey = group?.ModeKey;

            _logger.LogDebug("Group {GroupId} has mode: {ModeKey}", groupId, modeKey ?? "null");

            return modeKey;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting mode for group {GroupId}", groupId);
            throw;
        }
    }

    public async Task<bool> ValidateGroupModeAsync(Guid tenantId, string modeKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(modeKey))
        {
            _logger.LogWarning("Attempted to validate null or empty mode key for tenant {TenantId}", tenantId);
            return false;
        }

        try
        {
            var enabledModes = await GetEnabledTenantModesAsync(tenantId, cancellationToken);
            var isValid = enabledModes.Contains(modeKey);

            _logger.LogDebug("Mode validation for tenant {TenantId}, mode {ModeKey}: {IsValid}",
                tenantId, modeKey, isValid);

            return isValid;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating mode {ModeKey} for tenant {TenantId}", modeKey, tenantId);
            throw;
        }
    }

    public async Task<bool> CanUploadPhotoForGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            var groupMode = await GetGroupModeAsync(groupId, cancellationToken);
            var canUpload = groupMode == SUPERVISOR_ASSISTED;

            _logger.LogDebug("Photo upload permission for group {GroupId} (mode: {Mode}): {CanUpload}",
                groupId, groupMode ?? "null", canUpload);

            return canUpload;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking photo upload permission for group {GroupId}", groupId);
            throw;
        }
    }

    public async Task<bool> RequiresSelfOnboardingForGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            var groupMode = await GetGroupModeAsync(groupId, cancellationToken);
            var requiresSelf = groupMode == SELF_SERVICE;

            _logger.LogDebug("Self-onboarding requirement for group {GroupId} (mode: {Mode}): {RequiresSelf}",
                groupId, groupMode ?? "null", requiresSelf);

            return requiresSelf;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking self-onboarding requirement for group {GroupId}", groupId);
            throw;
        }
    }

    public async Task<GroupModeConfigDto> GetGroupConfigAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Obtener grupo con modo y nombre del modo
            var groupInfo = await _context.Groups
                .AsNoTracking()
                .Where(g => g.GroupId == groupId)
                .Select(g => new
                {
                    g.ModeKey,
                    ModeName = g.Mode != null ? g.Mode.Name : null
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (groupInfo == null)
            {
                _logger.LogWarning("Group {GroupId} not found", groupId);
                throw new InvalidOperationException($"Group {groupId} not found");
            }

            var config = new GroupModeConfigDto
            {
                GroupMode = groupInfo.ModeKey,
                GroupModeName = groupInfo.ModeName,
                HasModeAssigned = !string.IsNullOrEmpty(groupInfo.ModeKey),
                CanUploadPhotoOnCreate = groupInfo.ModeKey == SUPERVISOR_ASSISTED,
                RequiresSelfOnboarding = groupInfo.ModeKey == SELF_SERVICE
            };

            _logger.LogDebug("Group config for {GroupId}: Mode={Mode}, CanUpload={CanUpload}, RequiresSelf={RequiresSelf}",
                groupId, config.GroupMode ?? "null", config.CanUploadPhotoOnCreate, config.RequiresSelfOnboarding);

            return config;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting group config for group {GroupId}", groupId);
            throw;
        }
    }
}
