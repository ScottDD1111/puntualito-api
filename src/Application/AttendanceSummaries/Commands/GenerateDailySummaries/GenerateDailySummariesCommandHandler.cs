using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.AttendanceSummaries.Commands.GenerateDailySummaries;

public class GenerateDailySummariesCommandHandler : IRequestHandler<GenerateDailySummariesCommand, GenerateDailySummariesResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IDailyAttendanceService _attendanceService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public GenerateDailySummariesCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IDailyAttendanceService attendanceService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _attendanceService = attendanceService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<GenerateDailySummariesResult> Handle(GenerateDailySummariesCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Generating daily attendance summaries", typeof(GenerateDailySummariesCommandHandler));

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return GenerateDailySummariesResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return GenerateDailySummariesResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions: Only ADMIN and SUPER_ADMIN can generate summaries
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canGenerate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canGenerate)
            {
                return GenerateDailySummariesResult.Failure("Solo administradores pueden generar resúmenes de asistencia");
            }

            // 3. Determine target tenant
            Guid targetTenantId;
            if (currentPersona.TenantId == null)
            {
                // SUPER_ADMIN must specify tenant
                if (!request.TenantId.HasValue)
                {
                    return GenerateDailySummariesResult.Failure("Debe especificar un TenantId para generar resúmenes como usuario global");
                }

                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId.Value && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return GenerateDailySummariesResult.Failure("El tenant especificado no existe o no está activo");
                }

                targetTenantId = request.TenantId.Value;
            }
            else
            {
                // ADMIN uses their tenant
                targetTenantId = currentPersona.TenantId.Value;
            }

            // 4. Determine work date
            var workDate = request.Date ?? DateOnly.FromDateTime(DateTime.Today);

            // 5. Generate summaries
            var count = await _attendanceService.GenerateDailySummariesAsync(targetTenantId, workDate, cancellationToken);

            _logger.LogInformation("Generated {Count} attendance summaries for tenant {TenantId} on {Date}",
                typeof(GenerateDailySummariesCommandHandler), count, targetTenantId, workDate);

            return GenerateDailySummariesResult.Success(count, workDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating daily attendance summaries",
                typeof(GenerateDailySummariesCommandHandler));
            return GenerateDailySummariesResult.Failure("Error interno del sistema al generar resúmenes de asistencia");
        }
    }
}
