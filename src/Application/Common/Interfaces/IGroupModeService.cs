using CleanArchitecture.Application.Common.Models;

namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Servicio para gestionar y validar modos de operación por grupo
/// </summary>
public interface IGroupModeService
{
    /// <summary>
    /// Obtiene los modos habilitados para un tenant específico
    /// </summary>
    /// <param name="tenantId">ID del tenant</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>Lista de ModeKeys habilitados para el tenant</returns>
    Task<List<string>> GetEnabledTenantModesAsync(Guid tenantId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene el modo asignado a un grupo específico
    /// </summary>
    /// <param name="groupId">ID del grupo</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>ModeKey del grupo o null si no tiene modo asignado</returns>
    Task<string?> GetGroupModeAsync(Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Valida si un modo específico está habilitado para un tenant
    /// </summary>
    /// <param name="tenantId">ID del tenant</param>
    /// <param name="modeKey">Clave del modo a validar</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>True si el modo está habilitado para el tenant</returns>
    Task<bool> ValidateGroupModeAsync(Guid tenantId, string modeKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determina si se puede subir fotos al crear personas en un grupo específico
    /// </summary>
    /// <param name="groupId">ID del grupo</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>True si se permite upload de fotos (modo SUPERVISOR_ASSISTED)</returns>
    Task<bool> CanUploadPhotoForGroupAsync(Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determina si las personas del grupo requieren onboarding personal
    /// </summary>
    /// <param name="groupId">ID del grupo</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>True si requiere self-onboarding (modo SELF_SERVICE)</returns>
    Task<bool> RequiresSelfOnboardingForGroupAsync(Guid groupId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Obtiene información detallada del modo y configuración de un grupo
    /// </summary>
    /// <param name="groupId">ID del grupo</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>Configuración del grupo para operaciones de frontend</returns>
    Task<GroupModeConfigDto> GetGroupConfigAsync(Guid groupId, CancellationToken cancellationToken = default);
}

/// <summary>
/// DTO para configuración de modo de un grupo
/// </summary>
public class GroupModeConfigDto
{
    public string? GroupMode { get; set; }
    public string? GroupModeName { get; set; }
    public bool CanUploadPhotoOnCreate { get; set; }
    public bool RequiresSelfOnboarding { get; set; }
    public bool HasModeAssigned { get; set; }
}
