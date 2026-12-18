namespace CleanArchitecture.Application.Common.Interfaces;

/// <summary>
/// Servicio para manejar el contexto del tenant actual en la petición
/// </summary>
public interface ITenantContextService
{
    /// <summary>
    /// Obtiene el TenantId del contexto actual
    /// </summary>
    Guid? GetTenantId();

    /// <summary>
    /// Establece el TenantId en el contexto actual
    /// </summary>
    void SetTenantId(Guid tenantId);
}
