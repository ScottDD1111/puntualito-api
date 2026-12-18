using CleanArchitecture.Application.Common.Seguridad;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using CleanArchitecture.Domain.Entities;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupPersons;

public record GetGroupPersonsQuery(
    Guid GroupId,
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    bool? IsActive = null
) : IRequest<PaginatedList<GroupPersonDto>>;

/// <summary>
/// La nomina de un grupo.
///
/// OJO CON EL FILTRO DE EMPRESA: esta consulta recibe un GroupId por la ruta y antes lo usaba
/// tal cual, sin acotar por tenant. El ADMIN de una empresa, con su propio token valido,
/// obtenia la nomina completa de un grupo de OTRA empresa —nombres, apellidos y numeros de
/// documento—. Verificado en vivo el 2026-10-12 con dos empresas montadas a la vez.
///
/// En un SaaS multi-tenant esa es la peor categoria de bug, asi que todo lo que se lee aca
/// pasa por el tenant de QUIEN PREGUNTA, no por el id que mando.
/// </summary>
public class GetGroupPersonsQueryHandler : IRequestHandler<GetGroupPersonsQuery, PaginatedList<GroupPersonDto>>
{
    private readonly IApplicationDbContext _context;
    private readonly IGroupModeService _groupModeService;
    private readonly ITenantContextService _tenantContext;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _rolePermissionService;

    public GetGroupPersonsQueryHandler(
        IApplicationDbContext context,
        IGroupModeService groupModeService,
        ITenantContextService tenantContext,
        IUser currentUser,
        IRolePermissionService rolePermissionService)
    {
        _context = context;
        _groupModeService = groupModeService;
        _tenantContext = tenantContext;
        _currentUser = currentUser;
        _rolePermissionService = rolePermissionService;
    }

    public async Task<PaginatedList<GroupPersonDto>> Handle(GetGroupPersonsQuery request, CancellationToken cancellationToken)
    {
        // null = SUPER_ADMIN, que puede ver cualquier empresa. Para el resto, la suya.
        var tenantDeQuienPregunta = await AlcanceDeEmpresa.DeQuienPreguntaAsync(
            _currentUser, _tenantContext, _rolePermissionService);

        // Verificar que el grupo existe EN SU EMPRESA y obtener información del modo
        var group = await _context.Groups
            .Include(g => g.Mode)
            .FirstOrDefaultAsync(
                g => g.GroupId == request.GroupId
                     && (tenantDeQuienPregunta == null || g.TenantId == tenantDeQuienPregunta),
                cancellationToken);

        if (group == null)
        {
            // A proposito NotFound y no Forbidden: un grupo de otra empresa tiene que verse
            // igual que uno que no existe. Distinguirlos deja averiguar, probando ids, que
            // grupos tiene la competencia.
            throw new NotFoundException(nameof(Group), request.GroupId.ToString());
        }

        // Obtener configuración del modo del grupo
        var groupConfig = await _groupModeService.GetGroupConfigAsync(request.GroupId, cancellationToken);

        // Construir query base - using Personas instead of Persons
        //
        // El filtro por empresa va TAMBIEN sobre las personas, no solo sobre el grupo: son dos
        // columnas distintas y basta una fila con el GroupId de un grupo ajeno para que se
        // cuele. Cuesta nada y cierra el agujero por los dos lados.
        var query = _context.Personas
            .Where(p => p.GroupId == request.GroupId
                        && (tenantDeQuienPregunta == null || p.TenantId == tenantDeQuienPregunta));

        // Aplicar filtros opcionales
        if (request.IsActive.HasValue)
        {
            query = query.Where(p => p.IsActive == request.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(p =>
                p.FirstName.ToLower().Contains(searchTerm) ||
                p.LastName.ToLower().Contains(searchTerm) ||
                (p.DocumentNumber != null && p.DocumentNumber.Contains(searchTerm))
            );
        }

        // Ordenar por nombre
        query = query.OrderBy(p => p.FirstName).ThenBy(p => p.LastName);

        // Contar total ANTES de paginar
        var totalCount = await query.CountAsync(cancellationToken);

        // Paginar
        var personas = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(cancellationToken);

        // Proyectar a DTO con información del modo
        var personDtos = personas.Select(p => new GroupPersonDto
        {
            PersonId = p.PersonaId,
            FirstName = p.FirstName,
            LastName = p.LastName,
            DocumentNumber = p.DocumentNumber,
            IsActive = p.IsActive,
            HasBiometricData = p.EnrollmentStatus == EnrollmentStatus.Enrolled,
            CreatedAt = p.Created.DateTime,
            // Campos relacionados con el modo del grupo
            GroupMode = groupConfig.GroupMode,
            GroupModeName = groupConfig.GroupModeName,
            HasPhoto = !string.IsNullOrEmpty(p.ProfilePhotoUrl),
            EnrollmentStatus = p.EnrollmentStatus.ToString(),
            EnrollmentMethod = p.EnrollmentMethod,
            ReadyForAttendance = GetReadyForAttendanceStatus(p, groupConfig),
            StatusMessage = GetStatusMessage(p, groupConfig)
        }).ToList();

        return new PaginatedList<GroupPersonDto>(
            personDtos,
            totalCount,
            request.PageNumber,
            request.PageSize
        );
    }

    private static bool GetReadyForAttendanceStatus(Persona persona, GroupModeConfigDto groupConfig)
    {
        if (!persona.IsActive) return false;

        return groupConfig.GroupMode switch
        {
            "SELF_SERVICE" => persona.EnrollmentStatus == EnrollmentStatus.Enrolled &&
                             persona.EnrollmentMethod == "SELF",
            "SUPERVISOR_ASSISTED" => !string.IsNullOrEmpty(persona.ProfilePhotoUrl) &&
                                   (persona.EnrollmentStatus == EnrollmentStatus.Enrolled ||
                                    persona.EnrollmentStatus == EnrollmentStatus.Pending),
            _ => false
        };
    }

    private static string GetStatusMessage(Persona persona, GroupModeConfigDto groupConfig)
    {
        if (!persona.IsActive) return "Inactivo";

        return groupConfig.GroupMode switch
        {
            "SELF_SERVICE" => persona.EnrollmentStatus switch
            {
                EnrollmentStatus.Pending => "Esperando onboarding en app móvil",
                EnrollmentStatus.Enrolled when persona.EnrollmentMethod == "SELF" => "Listo para marcaje personal",
                EnrollmentStatus.Enrolled => "Enrollment incompleto",
                _ => "Estado desconocido"
            },
            "SUPERVISOR_ASSISTED" => (persona.EnrollmentStatus, !string.IsNullOrEmpty(persona.ProfilePhotoUrl)) switch
            {
                (_, false) => "Pendiente: Subir foto",
                (EnrollmentStatus.Pending, true) => "Listo para marcaje supervisado",
                (EnrollmentStatus.Enrolled, true) => "Listo para marcaje supervisado",
                _ => "Estado desconocido"
            },
            _ => "Grupo sin modo asignado"
        };
    }
}
