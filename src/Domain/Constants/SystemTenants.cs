namespace CleanArchitecture.Domain.Constants;

/// <summary>
/// Constantes para tenants del sistema
/// </summary>
public static class SystemTenants
{
    /// <summary>
    /// ID del tenant SYSTEM usado para auditar eventos sin contexto de tenant
    /// (errores en endpoints públicos, logs del sistema, etc.)
    /// </summary>
    public static readonly Guid SystemTenantId = new("00000000-0000-0000-0000-000000000001");

    /// <summary>
    /// Código del tenant SYSTEM
    /// </summary>
    public const string SystemTenantCode = "SYSTEM";
}
