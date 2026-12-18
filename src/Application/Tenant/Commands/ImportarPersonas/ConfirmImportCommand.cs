using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Planillas;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Domain.Helpers;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Tenants.Commands.ImportarPersonas;

/// <summary>
/// Escribe lo que el preview mostro. Crea los grupos que falten y las personas.
///
/// Spec: specs/puesta-en-marcha/design.md, seccion 2.
/// </summary>
public record ConfirmImportCommand : IRequest<ConfirmImportResult>
{
    public byte[] Contenido { get; init; } = Array.Empty<byte>();
    public string? TokenDeConfirmacion { get; init; }
}

public class ConfirmImportResult
{
    public bool EsValida { get; init; }
    public string? Error { get; init; }

    public int GruposCreados { get; init; }
    public int PersonasCreadas { get; init; }
    public int PersonasOmitidas { get; init; }
    public int CodigosGenerados { get; init; }

    /// <summary>Asignaciones de turno creadas: 5 por grupo, de lunes a viernes.</summary>
    public int AsignacionesDeTurno { get; init; }

    /// <summary>Tarifas por hora creadas, una por fila que la traia.</summary>
    public int TarifasCargadas { get; init; }

    public List<ProblemaDeFilaDto> FilasOmitidas { get; init; } = new();

    public static ConfirmImportResult Invalida(string error) => new() { EsValida = false, Error = error };
}

public class ConfirmImportCommandHandler : IRequestHandler<ConfirmImportCommand, ConfirmImportResult>
{
    /// <summary>Tipo generico para los grupos que nacen de una planilla.</summary>
    private const string TipoDeGrupoPorDefecto = "DEPARTAMENTO";

    /// <summary>
    /// Alcanza para que alguien de vacaciones vuelva y active, y es corto para que un papel
    /// traspapelado no quede sirviendo un ano. Spec seccion 3.
    /// </summary>
    public const int DiasDeVigenciaDelCodigo = 30;

    /// <summary>Lunes a viernes. Una sola definicion, compartida con el preview.</summary>
    private static readonly WorkDayOfWeek[] DiasLaborables =
        PreviewImportCommandHandler.DiasLaborables;

    private readonly IApplicationDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAppLogger _logger;

    public ConfirmImportCommandHandler(
        IApplicationDbContext context,
        ICurrentUserService currentUser,
        IAppLogger logger)
    {
        _context = context;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<ConfirmImportResult> Handle(ConfirmImportCommand request, CancellationToken cancellationToken)
    {
        var tenantId = _currentUser.TenantId;
        if (tenantId is null || tenantId == Guid.Empty)
        {
            return ConfirmImportResult.Invalida("No se pudo determinar la empresa del usuario.");
        }

        // El token ata esta confirmacion a la planilla que el usuario vio. Si la corrigio
        // despues del preview, tiene que volver a previsualizar: confirmar a ciegas un
        // archivo distinto del que se mostro es peor que pedirle un clic mas.
        if (!TokenDePlanilla.Coincide(request.TokenDeConfirmacion, request.Contenido, tenantId.Value))
        {
            return ConfirmImportResult.Invalida(
                "La planilla cambio desde la previsualizacion. Volve a previsualizarla antes de confirmar.");
        }

        using var stream = new MemoryStream(request.Contenido);
        var lectura = PlanillaDePersonas.Leer(stream);

        if (!lectura.EsValida)
        {
            return ConfirmImportResult.Invalida(lectura.Error!);
        }

        var admin = await ResolverAdminAsync(tenantId.Value, cancellationToken);
        if (admin is null)
        {
            return ConfirmImportResult.Invalida(
                "La empresa no tiene un administrador activo que pueda dirigir los grupos nuevos.");
        }

        var tipoDeGrupo = await _context.GroupTypeDefinitions
            .FirstOrDefaultAsync(t => t.TypeKey == TipoDeGrupoPorDefecto && t.IsActive, cancellationToken);

        if (tipoDeGrupo is null)
        {
            return ConfirmImportResult.Invalida(
                $"No existe el tipo de grupo {TipoDeGrupoPorDefecto} en el catalogo del sistema.");
        }

        var modoPrimario = await ResolverModoPrimarioAsync(tenantId.Value, cancellationToken);

        // --- turnos ---
        // Se resuelve ANTES de tocar nada: las filas con un turno invalido o con un grupo
        // en conflicto no se importan, y tienen que quedar afuera tambien de la cuenta de
        // personas. Mismo helper que usa el preview.
        var turnosDelTenant = await _context.ShiftTemplates
            .Where(t => t.TenantId == tenantId && t.IsActive)
            .ToDictionaryAsync(t => t.Code.ToUpperInvariant(), t => t.ShiftTemplateId, cancellationToken);

        var turnos = TurnosDeLaPlanilla.Resolver(lectura.Filas, turnosDelTenant);

        // --- grupos ---
        var grupos = await _context.Groups
            .Where(g => g.TenantId == tenantId && !g.Archived)
            .ToDictionaryAsync(g => g.Name, g => g, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var gruposCreados = 0;

        var filasImportables = lectura.Filas
            .Where(f => !turnos.FilasOmitidas.Contains(f.NumeroDeFila))
            .ToList();

        foreach (var nombre in filasImportables.Select(f => f.Grupo.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (grupos.ContainsKey(nombre))
            {
                continue;
            }

            var grupo = new Group
            {
                GroupId = Guid.NewGuid(),
                TenantId = tenantId.Value,
                Name = nombre,
                GroupTypeDefinitionId = tipoDeGrupo.GroupTypeDefinitionId,
                // El director puede ser el ADMIN de la empresa: CreateGroupCommandHandler
                // acepta DIRECTOR, ADMIN o SUPER_ADMIN. No hace falta el flag directorRole.
                DirectorPersonaId = admin.PersonaId,
                ModeKey = modoPrimario,
                IsActive = true,
            };

            _context.Groups.Add(grupo);
            grupos[nombre] = grupo;
            gruposCreados++;
        }

        // --- personas ---
        var documentos = filasImportables.Select(f => f.Documento).ToList();
        var yaExisten = await _context.Personas
            .Where(p => p.TenantId == tenantId && p.DocumentNumber != null && documentos.Contains(p.DocumentNumber))
            .Select(p => p.DocumentNumber!)
            .ToListAsync(cancellationToken);

        var existentes = new HashSet<string>(yaExisten, StringComparer.OrdinalIgnoreCase);

        var rolWorker = await _context.Roles.FirstOrDefaultAsync(r => r.RoleKey == "WORKER", cancellationToken);
        var omitidas = lectura.Problemas
            .Concat(turnos.Problemas)
            .Select(p => new ProblemaDeFilaDto(p.NumeroDeFila, p.Problema, p.Detalle))
            .ToList();

        var creadas = 0;
        var tarifasCargadas = 0;
        var ahora = DateTime.UtcNow;

        var zonaDelTenant = await _context.Tenants
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.Timezone)
            .FirstOrDefaultAsync(cancellationToken);

        // Los codigos ya emitidos. El indice es unico GLOBAL, asi que una colision tiraria
        // el SaveChanges entero y se perderia la importacion.
        var codigosUsados = new HashSet<string>(
            await _context.ActivationCodes
                .Select(c => c.Code)
                .ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        foreach (var fila in filasImportables)
        {
            // Una persona que ya esta no se pisa: la planilla es un alta, no una
            // sincronizacion. Sobreescribir datos de alguien que ya trabaja ahi, en silencio
            // y en lote, es peor que no importarlo.
            if (existentes.Contains(fila.Documento))
            {
                omitidas.Add(new ProblemaDeFilaDto(
                    fila.NumeroDeFila, "la persona ya existe", $"documento {fila.Documento}"));
                continue;
            }

            var persona = new Persona
            {
                PersonaId = Guid.NewGuid(),
                TenantId = tenantId.Value,
                DocumentNumber = fila.Documento,
                FirstName = fila.Nombre,
                LastName = fila.Apellido,
                Position = fila.Puesto ?? string.Empty,
                Email = fila.Email,
                GroupId = grupos[fila.Grupo.Trim()].GroupId,
                IsActive = true,
                HasMobileAccess = true,
                CanMarkOwnAttendance = true,
                // Nace sin credenciales: las elige la persona al activarse con su codigo.
                HasCredentials = false,
                EnrollmentStatus = EnrollmentStatus.Pending,
            };

            _context.Personas.Add(persona);

            if (rolWorker is not null)
            {
                _context.PersonaRoles.Add(PersonaRole.Create(
                    personaId: persona.PersonaId,
                    roleId: rolWorker.RoleId,
                    assignedBy: "PUESTA_EN_MARCHA",
                    priority: 0));
            }

            // La tarifa de la fila, si vino. Sin esto la columna se leia y se tiraba: la
            // plantilla la pedia, el parser la parseaba, y HourlyRates quedaba vacio. Y
            // laborCosts es el unico flag que viene prendido por defecto en v1, asi que el
            // modulo que se vende incluido arrancaba sin un solo numero.
            if (fila.TarifaPorHora is { } tarifa)
            {
                _context.HourlyRates.Add(new HourlyRate
                {
                    HourlyRateId = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    PersonaId = persona.PersonaId,
                    RateType = RateType.Regular,
                    RatePerHour = tarifa,
                    // Desde hoy EN LA EMPRESA, no en UTC: a las 22:00 de Montevideo ya es
                    // manana en Greenwich, y la tarifa quedaria vigente desde el dia
                    // siguiente al que la cargaron.
                    EffectiveFrom = DateOnly.FromDateTime(
                        HoraLocalDelTenant.Convertir(ahora, zonaDelTenant, out _)),
                    EffectiveTo = null,
                    IsActive = true,
                    Description = "Cargada desde la planilla de puesta en marcha",
                });
                tarifasCargadas++;
            }

            _context.ActivationCodes.Add(new ActivationCode
            {
                ActivationCodeId = Guid.NewGuid(),
                TenantId = tenantId.Value,
                PersonaId = persona.PersonaId,
                Code = GenerarCodigoUnico(codigosUsados),
                ExpiresAt = ahora.AddDays(DiasDeVigenciaDelCodigo),
            });

            existentes.Add(fila.Documento);
            creadas++;
        }

        // --- asignaciones de turno ---
        // Cinco por grupo, de lunes a viernes. Sin esto la persona nace sin horario
        // esperado: el summary queda con IsScheduledToWork=false y Reportes muestra CERO
        // aunque haya fichado. Medido con una empresa real antes de este cambio.
        var asignaciones = await CrearAsignacionesAsync(
            tenantId.Value, grupos, turnos.TurnoPorGrupo, ahora, zonaDelTenant, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Puesta en marcha: {Grupos} grupos y {Personas} personas creadas para el tenant {TenantId}; {Omitidas} filas omitidas",
            typeof(ConfirmImportCommandHandler), gruposCreados, creadas, tenantId, omitidas.Count);

        return new ConfirmImportResult
        {
            EsValida = true,
            GruposCreados = gruposCreados,
            PersonasCreadas = creadas,
            PersonasOmitidas = omitidas.Count,
            CodigosGenerados = creadas,
            AsignacionesDeTurno = asignaciones,
            TarifasCargadas = tarifasCargadas,
            FilasOmitidas = omitidas.OrderBy(o => o.Fila).ToList(),
        };
    }

    /// <summary>
    /// Cinco asignaciones por grupo, de lunes a viernes, apuntando al turno de la planilla.
    ///
    /// NO pisa lo que ya hay: si el grupo ya tiene una asignacion activa para ese dia, se
    /// respeta. Una segunda planilla sobre una empresa andando no tiene por que cambiarle
    /// el horario a gente que ya esta trabajando, y menos en silencio.
    /// </summary>
    private async Task<int> CrearAsignacionesAsync(
        Guid tenantId,
        IReadOnlyDictionary<string, Group> grupos,
        IReadOnlyDictionary<string, Guid> turnoPorGrupo,
        DateTime ahoraUtc,
        string? zonaDelTenant,
        CancellationToken cancellationToken)
    {
        if (turnoPorGrupo.Count == 0)
        {
            return 0;
        }

        var idsDeGrupo = turnoPorGrupo.Keys
            .Where(grupos.ContainsKey)
            .Select(nombre => grupos[nombre].GroupId)
            .ToList();

        // Las que ya existen, para no duplicar. Un grupo recien creado no tiene ninguna,
        // pero uno reutilizado de una importacion anterior si.
        var yaAsignados = await _context.ScheduleAssignments
            .Where(a => a.TenantId == tenantId
                        && a.GroupId != null
                        && idsDeGrupo.Contains(a.GroupId.Value)
                        && a.IsActive)
            .Select(a => new { GroupId = a.GroupId!.Value, a.DayOfWeek })
            .ToListAsync(cancellationToken);

        var existentes = yaAsignados
            .Select(a => (a.GroupId, a.DayOfWeek))
            .ToHashSet();

        var desde = DateOnly.FromDateTime(HoraLocalDelTenant.Convertir(ahoraUtc, zonaDelTenant, out _));
        var creadas = 0;

        foreach (var (nombreDeGrupo, shiftTemplateId) in turnoPorGrupo)
        {
            if (!grupos.TryGetValue(nombreDeGrupo, out var grupo))
            {
                continue;
            }

            foreach (var dia in DiasLaborables)
            {
                if (existentes.Contains((grupo.GroupId, dia)))
                {
                    continue;
                }

                _context.ScheduleAssignments.Add(new ScheduleAssignment
                {
                    ScheduleAssignmentId = Guid.NewGuid(),
                    TenantId = tenantId,
                    ShiftTemplateId = shiftTemplateId,
                    GroupId = grupo.GroupId,
                    PersonaId = null,
                    DayOfWeek = dia,
                    EffectiveFrom = desde,
                    EffectiveTo = null,
                    IsActive = true,
                });
                creadas++;
            }
        }

        return creadas;
    }

    /// <summary>
    /// Reintenta ante colision. Con 31 caracteres y largo 8 el espacio es enorme, pero el
    /// indice unico por (TenantId, Code) convierte una colision en un SaveChanges fallido
    /// que se lleva puesta la importacion entera.
    /// </summary>
    private static string GenerarCodigoUnico(HashSet<string> yaUsados)
    {
        for (var intento = 0; intento < 20; intento++)
        {
            var codigo = GeneradorDeCodigos.Generar();
            if (yaUsados.Add(codigo))
            {
                return codigo;
            }
        }

        throw new InvalidOperationException(
            "No se pudo generar un codigo de activacion unico despues de 20 intentos.");
    }

    private async Task<Persona?> ResolverAdminAsync(Guid tenantId, CancellationToken cancellationToken)
        => await _context.Personas
            .Where(p => p.TenantId == tenantId
                        && p.IsActive
                        && p.PersonaRoles!.Any(pr => pr.IsActive && pr.Role!.RoleKey == "ADMIN"))
            .OrderBy(p => p.Created)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// El modo con el que nacen los grupos. Se toma el de menor Priority de la empresa; si
    /// no hay ninguno configurado, queda null y el grupo usa el default del sistema.
    /// </summary>
    private async Task<string?> ResolverModoPrimarioAsync(Guid tenantId, CancellationToken cancellationToken)
        => await _context.TenantModes
            .Where(tm => tm.TenantId == tenantId && tm.IsEnabled)
            .OrderBy(tm => tm.Priority)
            .Select(tm => tm.Mode!.ModeKey)
            .FirstOrDefaultAsync(cancellationToken);
}
