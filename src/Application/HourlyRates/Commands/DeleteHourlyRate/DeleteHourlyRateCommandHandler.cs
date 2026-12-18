using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.HourlyRates.Commands.DeleteHourlyRate;

public class DeleteHourlyRateCommandHandler : IRequestHandler<DeleteHourlyRateCommand, HourlyRateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteHourlyRateCommandHandler(
        IApplicationDbContext context,
        IUser currentUserService,
        IAppLogger logger,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
        _permissionService = permissionService;
    }

    public async Task<HourlyRateResult> Handle(DeleteHourlyRateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting hourly rate {HourlyRateId}", typeof(DeleteHourlyRateCommandHandler), request.HourlyRateId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return HourlyRateResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return HourlyRateResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canDelete = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canDelete)
            {
                return HourlyRateResult.Failure("Solo administradores pueden eliminar tarifas por hora");
            }

            // 3. Find the rate
            var rate = await _context.HourlyRates
                .FirstOrDefaultAsync(h => h.HourlyRateId == request.HourlyRateId && !h.Archived, cancellationToken);

            if (rate == null)
            {
                return HourlyRateResult.Failure("Tarifa por hora no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != rate.TenantId)
            {
                return HourlyRateResult.Failure("No tiene permisos para eliminar esta tarifa");
            }

            // 5. Soft delete (archive)
            rate.Archived = true;
            rate.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Hourly rate deleted successfully: {HourlyRateId}",
                typeof(DeleteHourlyRateCommandHandler), rate.HourlyRateId);

            return HourlyRateResult.Success(rate.HourlyRateId, null!);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting hourly rate {HourlyRateId}",
                typeof(DeleteHourlyRateCommandHandler), request.HourlyRateId);
            return HourlyRateResult.Failure("Error interno del sistema al eliminar la tarifa");
        }
    }
}
