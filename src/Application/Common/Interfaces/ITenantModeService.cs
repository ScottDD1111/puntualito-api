namespace CleanArchitecture.Application.Common.Interfaces;

public interface ITenantModeService
{
    Task<string> GetPrimaryTenantModeAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<List<string>> GetEnabledTenantModesAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<bool> IsModeEnabledAsync(Guid tenantId, string modeKey, CancellationToken cancellationToken = default);
    Task<bool> ValidateEnrollmentMethodAsync(Guid tenantId, string enrollmentMethod, CancellationToken cancellationToken = default);
    Task<bool> CanUploadPhotoOnCreateAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task<bool> RequiresSelfOnboardingAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
