using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Planillas;
using CleanArchitecture.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;

/// <summary>
/// Analiza la planilla y devuelve que se va a crear. NO ESCRIBE NADA.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 2.
/// </summary>
public record PreviewImportCommand : IRequest<PreviewImportResult>
{
    public byte[] Contenido { get; init; } = Array.Empty<byte>();
}

public class PreviewImportResult
{
    public bool EsValida { get; init; }
    public string? Error { get; init; }

    /// <summary>Grupos que NO existen todavia y se van a crear.</summary>
    public List<string> GruposACrear { get; init; } = new();

    /// <summary>Grupos de la planilla que ya existen: se reutilizan.</summary>
    public List<string> GruposExistentes { get; init; } = new();

    public int PersonasACrear { get; init; }
    public int PersonasQueYaExisten { get; init; }

    /// <summary>Asignaciones de turno que se van a crear: 5 por grupo, de lunes a viernes.</summary>
    public int AsignacionesDeTurno { get; init; }

    /// <summary>Cuantas filas traen tarifa por hora. Se crea una HourlyRate por cada una.</summary>
    public int TarifasACargar { get; init; }

    public List<ProblemaDeFilaDto> FilasConProblemas { get; init; } = new();

    public string? TokenDeConfirmacion { get; init; }

    public static PreviewImportResult Invalida(string error) => new() { EsValida = false, Error = error };
}

public record ProblemaDeFilaDto(int Fila, string Problema, string? Detalle);

public class PreviewImportCommandHandler : IRequestHandler<PreviewImportCommand, PreviewImportResult>
{
    /// <summary>
    /// Lunes a viernes. Decision del 2026-09-29 (knowledge/decisions.md): cubre la mayoria
    /// de los casos y meter dias variables en el Excel lo complica bastante. El que trabaja
    /// sabados lo ajusta despues en la pantalla de turnos.
    /// </summary>
    internal static readonly WorkDayOfWeek[] DiasLaborables =
    {
        WorkDayOfWeek.Monday,
        WorkDayOfWeek.Tuesday,
        WorkDayOfWeek.Wednesday,
        WorkDayOfWeek.Thursday,
        WorkDayOfWeek.Friday,
    };

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public PreviewImportCommandHandler(IApplicationDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<PreviewImportResult> Handle(PreviewImportCommand request, CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return PreviewImportResult.Invalida("No se pudo determinar la empresa del usuario.");
        }

        using var stream = new MemoryStream(request.Contenido);
        var lectura = PlanillaDePersonas.Leer(stream);

        if (!lectura.EsValida)
        {
            return PreviewImportResult.Invalida(lectura.Error!);
        }

        // Los grupos de la planilla, sin repetir. Se compara sin distinguir mayusculas,
        // igual que la unicidad de nombre de grupo.
        var gruposEnPlanilla = lectura.Filas
            .Select(f => f.Grupo.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var nombresExistentes = await _context.Groups
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && !g.Archived)
            .Select(g => g.Name)
            .ToListAsync(cancellationToken);

        var existentes = new HashSet<string>(nombresExistentes, StringComparer.OrdinalIgnoreCase);

        var documentos = lectura.Filas.Select(f => f.Documento).ToList();
        var yaExisten = await _context.Personas
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.DocumentNumber != null && documentos.Contains(p.DocumentNumber))
            .CountAsync(cancellationToken);

        // La misma regla que aplica la confirmacion, desde el mismo helper: lo que se
        // muestra aca es exactamente lo que se va a escribir.
        var turnosDelTenant = await _context.ShiftTemplates
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId && t.IsActive)
            .ToDictionaryAsync(t => t.Code.ToUpperInvariant(), t => t.ShiftTemplateId, cancellationToken);

        var turnos = TurnosDeLaPlanilla.Resolver(lectura.Filas, turnosDelTenant);

        var problemas = lectura.Problemas
            .Concat(turnos.Problemas)
            .Select(p => new ProblemaDeFilaDto(p.NumeroDeFila, p.Problema, p.Detalle))
            .OrderBy(p => p.Fila)
            .ToList();

        var filasImportables = lectura.Filas
            .Where(f => !turnos.FilasOmitidas.Contains(f.NumeroDeFila))
            .ToList();

        // Las asignaciones que YA existen no se vuelven a crear, asi que tampoco se
        // cuentan. Sin esto, una segunda planilla sobre grupos que ya tienen horario
        // prometia asignaciones que la confirmacion despues no iba a crear, y el cliente
        // veria un numero en el preview y otro en el resultado.
        var idsDeGruposConTurno = await _context.Groups
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && !g.Archived)
            .Select(g => new { g.GroupId, g.Name })
            .ToListAsync(cancellationToken);

        var idPorNombre = idsDeGruposConTurno
            .ToDictionary(g => g.Name, g => g.GroupId, StringComparer.OrdinalIgnoreCase);

        var yaAsignados = await _context.ScheduleAssignments
            .AsNoTracking()
            .Where(a => a.TenantId == tenantId && a.GroupId != null && a.IsActive)
            .Select(a => new { GroupId = a.GroupId!.Value, a.DayOfWeek })
            .ToListAsync(cancellationToken);

        var existentesPorDia = yaAsignados.Select(a => (a.GroupId, a.DayOfWeek)).ToHashSet();

        var asignacionesACrear = 0;
        foreach (var grupo in turnos.TurnoPorGrupo.Keys)
        {
            if (!idPorNombre.TryGetValue(grupo, out var groupId))
            {
                // Grupo nuevo: no tiene ninguna, van las cinco.
                asignacionesACrear += DiasLaborables.Length;
                continue;
            }

            asignacionesACrear += DiasLaborables.Count(d => !existentesPorDia.Contains((groupId, d)));
        }

        return new PreviewImportResult
        {
            EsValida = true,
            GruposACrear = gruposEnPlanilla.Where(g => !existentes.Contains(g)).ToList(),
            GruposExistentes = gruposEnPlanilla.Where(g => existentes.Contains(g)).ToList(),
            PersonasACrear = filasImportables.Count - yaExisten,
            PersonasQueYaExisten = yaExisten,
            AsignacionesDeTurno = asignacionesACrear,
            TarifasACargar = filasImportables.Count(f => f.TarifaPorHora.HasValue),
            FilasConProblemas = problemas,
            TokenDeConfirmacion = TokenDePlanilla.Calcular(request.Contenido, tenantId.Value),
        };
    }
}
