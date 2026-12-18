using CleanArchitecture.Application.Common.Interfaces;

namespace CleanArchitecture.Application.Common.Seguridad;

/// <summary>
/// Que empresa puede ver quien esta preguntando.
///
/// POR QUE EXISTE: una consulta que recibe un id por la ruta —un grupo, una persona, una
/// marca— y lo usa tal cual, sin acotar por empresa, devuelve datos de cualquier empresa a
/// cualquiera que adivine un id. Es la peor categoria de bug en un SaaS multi-tenant, y
/// aparecio de verdad: el 2026-10-12 se verifico que el ADMIN de una empresa obtenia la
/// nomina completa de un grupo de otra, con nombres y numeros de documento.
///
/// Estaba resuelto bien en algunos handlers y directamente ausente en otros, cada uno
/// reescribiendo las mismas quince lineas. Esto es ese criterio, en un solo lugar.
///
/// COMO SE USA en una consulta:
///
///     var alcance = await AlcanceDeEmpresa.DeQuienPreguntaAsync(_currentUser, _tenantContext, _roles);
///     var query = _context.Loquesea.Where(x => alcance == null || x.TenantId == alcance);
///
/// `null` significa "sin limite" y lo devuelve SOLO el SUPER_ADMIN, que no tiene empresa
/// propia. Para cualquier otro, no poder determinar la empresa es un error, no un permiso.
/// </summary>
public static class AlcanceDeEmpresa
{
    /// <summary>
    /// La empresa a la que hay que acotar la consulta, o null si quien pregunta es
    /// SUPER_ADMIN y puede ver todas.
    /// </summary>
    /// <exception cref="UnauthorizedAccessException">
    /// Si no hay sesion, o si quien pregunta no es SUPER_ADMIN y no se le puede determinar la
    /// empresa. Falla CERRADO a proposito: ante la duda, no mostrar.
    /// </exception>
    public static async Task<Guid?> DeQuienPreguntaAsync(
        IUser currentUser,
        ITenantContextService tenantContext,
        IRolePermissionService roles)
    {
        if (!Guid.TryParse(currentUser.PersonaId, out var personaId))
        {
            throw new UnauthorizedAccessException("No hay una sesión válida");
        }

        if (await roles.HasRoleAsync(personaId, "SUPER_ADMIN"))
        {
            return null;
        }

        return tenantContext.GetTenantId()
            ?? throw new UnauthorizedAccessException("No se pudo determinar la empresa de la sesión");
    }
}
