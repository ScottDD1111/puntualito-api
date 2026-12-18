using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.Tenants.Commands.AplicarUbicacion;

/// <summary>
/// Fija DONDE QUEDA LA EMPRESA: un punto y un radio, una sola vez, para todo el tenant.
///
/// POR QUE EXISTE: las columnas Tenants.Latitude/Longitude/RadiusMeters ya existian y no habia
/// NINGUN camino HTTP para escribirlas —PUT /api/tenants/{id} no las expone—, asi que la unica
/// forma de configurar el area de una empresa era un UPDATE a mano en la base. Se descubrio en
/// una prueba end-to-end: hubo que hacer exactamente eso para poder seguir.
///
/// POR QUE NO CREA UNA UBICACION POR GRUPO: la task 031 pedia crear una GroupLocation por cada
/// grupo del tenant, en una transaccion. Esa task se escribio ANTES de la decision del
/// 2026-10-06 (knowledge/decisions.md) de que la ubicacion vive en la EMPRESA y GroupLocations
/// queda como la excepcion para el grupo con sede propia. Con la herencia implementada, duplicar
/// el punto en N filas vuelve a traer los problemas que la decision resolvio: mudarse obligaria
/// a editar N filas, y un grupo creado despues naceria sin ubicacion y su gente no podria
/// fichar. Asi que este comando escribe UN punto, en la empresa, y los grupos sin ubicacion
/// propia lo heredan solos (LoginPersonaCommandHandler y AttendanceValidationService).
///
/// Se conserva del contrato original lo que le servia al dueño: saber a cuantos grupos les
/// aplica y cuantos siguen con su propia sede.
/// </summary>
public record AplicarUbicacionCommand : IRequest<AplicarUbicacionResult>
{
    public Guid TenantId { get; init; }
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public int RadiusMeters { get; init; }
}

public record AplicarUbicacionResult
{
    public bool EsValida { get; init; }
    public string? Error { get; init; }

    /// <summary>Grupos que no tienen sede propia y van a usar este punto.</summary>
    public int GruposQueHeredan { get; init; }

    /// <summary>Grupos con sede propia, que este punto NO pisa.</summary>
    public int GruposConUbicacionPropia { get; init; }

    public static AplicarUbicacionResult Falla(string error)
        => new() { EsValida = false, Error = error };
}

public class AplicarUbicacionCommandHandler
    : IRequestHandler<AplicarUbicacionCommand, AplicarUbicacionResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IRolePermissionService _permissionService;
    private readonly IAppLogger _logger;

    public AplicarUbicacionCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IRolePermissionService permissionService,
        IAppLogger logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _permissionService = permissionService;
        _logger = logger;
    }

    public async Task<AplicarUbicacionResult> Handle(
        AplicarUbicacionCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
        {
            return AplicarUbicacionResult.Falla("Usuario no autenticado");
        }

        // Proyeccion en vez de Include: el helper CreateMockDbSet del proyecto no soporta
        // .Include(), y este handler tiene que poder testearse.
        var quienLlama = await _context.Personas
            .Where(p => p.PersonaId == currentUserGuid)
            .Select(p => new { p.TenantId })
            .FirstOrDefaultAsync(cancellationToken);

        if (quienLlama is null)
        {
            return AplicarUbicacionResult.Falla("Usuario actual no encontrado");
        }

        var roles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
        if (!roles.Contains("ADMIN") && !roles.Contains("SUPER_ADMIN"))
        {
            return AplicarUbicacionResult.Falla(
                "Solo administradores pueden configurar la ubicación de la empresa");
        }

        // Un ADMIN solo toca su propia empresa. El SUPER_ADMIN (TenantId null) puede cualquiera.
        if (quienLlama.TenantId is Guid propio && propio != request.TenantId)
        {
            return AplicarUbicacionResult.Falla("No podés configurar la ubicación de otra empresa");
        }

        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.TenantId == request.TenantId && t.IsActive, cancellationToken);

        if (tenant is null)
        {
            return AplicarUbicacionResult.Falla("La empresa no existe o está inactiva");
        }

        tenant.Latitude = request.Latitude;
        tenant.Longitude = request.Longitude;
        tenant.RadiusMeters = request.RadiusMeters;

        // Dos consultas planas en vez de un subquery correlacionado: el helper CreateMockDbSet
        // del proyecto no traduce subqueries, y este conteo es justo lo que hay que testear.
        var gruposDelTenant = await _context.Groups
            .Where(g => g.TenantId == request.TenantId && !g.Archived)
            .Select(g => g.GroupId)
            .ToListAsync(cancellationToken);

        var gruposConSedePropia = await _context.GroupLocations
            .Where(gl => gl.TenantId == request.TenantId && gl.IsActive && !gl.Archived)
            .Select(gl => gl.GroupId)
            .ToListAsync(cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        var conPropia = gruposDelTenant.Count(gruposConSedePropia.Contains);
        var grupos = gruposDelTenant;

        _logger.LogInformation(
            "Ubicación de la empresa {TenantId} fijada; {Heredan} grupos la heredan y {Propias} tienen sede propia",
            typeof(AplicarUbicacionCommandHandler),
            request.TenantId, grupos.Count - conPropia, conPropia);

        return new AplicarUbicacionResult
        {
            EsValida = true,
            GruposQueHeredan = grupos.Count - conPropia,
            GruposConUbicacionPropia = conPropia,
        };
    }
}
