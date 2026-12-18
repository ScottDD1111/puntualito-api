using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.HourlyRates.Commands.UpdateHourlyRate;

public class UpdateHourlyRateCommandHandler : IRequestHandler<UpdateHourlyRateCommand, HourlyRateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateHourlyRateCommandHandler(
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

    public async Task<HourlyRateResult> Handle(UpdateHourlyRateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating hourly rate {HourlyRateId}", typeof(UpdateHourlyRateCommandHandler), request.HourlyRateId);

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
            var canUpdate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canUpdate)
            {
                return HourlyRateResult.Failure("Solo administradores pueden actualizar tarifas por hora");
            }

            // 3. Find the rate
            var rate = await _context.HourlyRates
                .Include(h => h.Group)
                .Include(h => h.EmployeeCategory)
                .Include(h => h.Persona)
                .FirstOrDefaultAsync(h => h.HourlyRateId == request.HourlyRateId && !h.Archived, cancellationToken);

            if (rate == null)
            {
                return HourlyRateResult.Failure("Tarifa por hora no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != rate.TenantId)
            {
                return HourlyRateResult.Failure("No tiene permisos para modificar esta tarifa");
            }

            // 5. Update the rate
            rate.RateType = request.RateType;
            rate.RatePerHour = request.RatePerHour;
            rate.Currency = request.Currency.ToUpperInvariant();
            rate.EffectiveFrom = request.EffectiveFrom;
            rate.EffectiveTo = request.EffectiveTo;
            rate.OvertimeAfterMinutes = request.OvertimeAfterMinutes;
            rate.OvertimeMultiplier = request.OvertimeMultiplier;
            rate.IsActive = request.IsActive;
            rate.Description = request.Description;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Hourly rate updated successfully: {HourlyRateId}",
                typeof(UpdateHourlyRateCommandHandler), rate.HourlyRateId);

            // 6. Prepare response
            var dto = new HourlyRateDto
            {
                HourlyRateId = rate.HourlyRateId,
                TenantId = rate.TenantId,
                GroupId = rate.GroupId,
                GroupName = rate.Group?.Name,
                EmployeeCategoryId = rate.EmployeeCategoryId,
                EmployeeCategoryName = rate.EmployeeCategory?.Name,
                EmployeeCategoryCode = rate.EmployeeCategory?.Code,
                PersonaId = rate.PersonaId,
                PersonaFullName = rate.Persona != null ? $"{rate.Persona.FirstName} {rate.Persona.LastName}" : null,
                RateType = rate.RateType,
                RatePerHour = rate.RatePerHour,
                Currency = rate.Currency,
                EffectiveFrom = rate.EffectiveFrom,
                EffectiveTo = rate.EffectiveTo,
                OvertimeAfterMinutes = rate.OvertimeAfterMinutes,
                OvertimeMultiplier = rate.OvertimeMultiplier,
                IsActive = rate.IsActive,
                Description = rate.Description,
                ScopeLevel = rate.GetScopeLevel(),
                Created = rate.Created,
                LastModified = rate.LastModified
            };

            return HourlyRateResult.Success(rate.HourlyRateId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating hourly rate {HourlyRateId}",
                typeof(UpdateHourlyRateCommandHandler), request.HourlyRateId);
            return HourlyRateResult.Failure("Error interno del sistema al actualizar la tarifa");
        }
    }
}
