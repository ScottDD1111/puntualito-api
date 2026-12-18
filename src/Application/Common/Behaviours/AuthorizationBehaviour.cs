using System.Reflection;
using CleanArchitecture.Application.Common.Exceptions;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Security;

namespace CleanArchitecture.Application.Common.Behaviours;

/// <summary>
/// Exige el rol declarado con [Authorize(Roles = "...")] sobre un Command o Query.
///
/// OJO CON DE DONDE SALEN LOS ROLES: este behaviour preguntaba por IIdentityService, que resuelve
/// contra el UserManager de ASP.NET Identity. Pero los roles de este producto NO viven ahi: viven
/// en PersonaRoles, y la tabla AspNetUsers ni siquiera existe en la base.
///
/// O sea que el atributo no estaba "inexacto": era una mina. Quien lo pusiera sobre un Query iba a
/// romper ese endpoint para TODOS, administradores incluidos, porque la consulta no encontraba al
/// usuario y devolvia false. Por eso no lo usaba nadie: cero ocurrencias de [Authorize] en todo
/// Application. La herramienta declarativa estaba ahi, parecia correcta y no funcionaba.
///
/// Ahora pregunta por IRolePermissionService.HasAnyRoleAsync, que es contra PersonaRoles y es lo
/// mismo que consultan a mano los handlers que SI chequean rol. Una sola fuente de verdad.
///
/// POR QUE IMPORTA QUE SEA DECLARATIVO: el chequeo escrito adentro del handler se puede olvidar, y
/// de hecho se olvido en cinco endpoints de lectura mientras los commands hermanos de la misma
/// carpeta si lo tenian. El atributo esta arriba del Query, se ve al abrir el archivo, y no
/// depende de que alguien se acuerde de llamar a algo.
/// </summary>
public class AuthorizationBehaviour<TRequest, TResponse>(
    IUser user,
    IRolePermissionService roles) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var authorizeAttributes = request.GetType().GetCustomAttributes<AuthorizeAttribute>();

        IEnumerable<AuthorizeAttribute> attributes =
            authorizeAttributes as AuthorizeAttribute[] ?? authorizeAttributes.ToArray();

        if (attributes.Any())
        {
            await ValidateAuthorization(attributes);
        }

        return await next();
    }

    private async Task ValidateAuthorization(IEnumerable<AuthorizeAttribute> authorizeAttributes)
    {
        ValidateAuthentication();
        IEnumerable<AuthorizeAttribute> attributes =
            authorizeAttributes as AuthorizeAttribute[] ?? authorizeAttributes.ToArray();
        await ValidateRoles(attributes);
        await ValidatePolicies(attributes);
    }

    private void ValidateAuthentication()
    {
        if (user.PersonaId == null)
        {
            throw new UnauthorizedAccessException();
        }
    }

    private async Task ValidateRoles(IEnumerable<AuthorizeAttribute> authorizeAttributes)
    {
        var authorizeAttributesWithRoles =
            authorizeAttributes.Where(authorizeAttribute => !string.IsNullOrWhiteSpace(authorizeAttribute.Roles));

        IEnumerable<AuthorizeAttribute> attributesWithRoles = authorizeAttributesWithRoles as AuthorizeAttribute[] ??
                                                              authorizeAttributesWithRoles.ToArray();

        if (!attributesWithRoles.Any()) return;

        if (!await HasValidRole(attributesWithRoles))
        {
            throw new ForbiddenAccessException();
        }
    }

    private async Task<bool> HasValidRole(IEnumerable<AuthorizeAttribute> authorizeAttributesWithRoles)
    {
        // El PersonaId del claim tiene que ser un Guid parseable. Si no lo es no hay sesion
        // valida, y la respuesta correcta es negar: falla cerrado, igual que AlcanceDeEmpresa.
        if (!Guid.TryParse(user.PersonaId, out var personaId))
        {
            return false;
        }

        foreach (var pedidos in authorizeAttributesWithRoles.Select(a => a.Roles.Split(',')))
        {
            var claves = pedidos
                .Select(r => r.Trim())
                .Where(r => r.Length > 0)
                .ToArray();

            if (claves.Length == 0) continue;

            // Alcanza con tener UNO de los roles listados en el atributo.
            if (await roles.HasAnyRoleAsync(personaId, claves))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Las POLITICAS siguen sin implementarse, y se niega a proposito en vez de dejarlas pasar.
    ///
    /// Resolvian por IIdentityService igual que los roles, o sea contra una tabla que no existe.
    /// Hoy no las usa nadie (cero ocurrencias de Policy en Application). Dejarlas devolviendo
    /// false silenciosamente seria repetir el problema que motivo este cambio: una guarda que
    /// parece puesta y no lo esta. Si alguien escribe [Authorize(Policy = "...")], que se entere
    /// al primer request y no en produccion.
    /// </summary>
    private static Task ValidatePolicies(IEnumerable<AuthorizeAttribute> authorizeAttributes)
    {
        var conPolitica = authorizeAttributes
            .Where(a => !string.IsNullOrWhiteSpace(a.Policy))
            .Select(a => a.Policy)
            .ToList();

        if (conPolitica.Count > 0)
        {
            throw new InvalidOperationException(
                "Las politicas de autorizacion no estan implementadas en este backend. " +
                $"Se pidieron: {string.Join(", ", conPolitica)}. Usa [Authorize(Roles = \"...\")].");
        }

        return Task.CompletedTask;
    }
}
