using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.UpdateShiftTemplate;

public class UpdateShiftTemplateCommandHandler : IRequestHandler<UpdateShiftTemplateCommand, ShiftTemplateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateShiftTemplateCommandHandler(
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

    public async Task<ShiftTemplateResult> Handle(UpdateShiftTemplateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating shift template {ShiftTemplateId}", typeof(UpdateShiftTemplateCommandHandler), request.ShiftTemplateId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return ShiftTemplateResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return ShiftTemplateResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canUpdate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canUpdate)
            {
                return ShiftTemplateResult.Failure("Solo administradores pueden actualizar plantillas de turno");
            }

            // 3. Find the template
            var template = await _context.ShiftTemplates
                .FirstOrDefaultAsync(s => s.ShiftTemplateId == request.ShiftTemplateId && !s.Archived, cancellationToken);

            if (template == null)
            {
                return ShiftTemplateResult.Failure("Plantilla de turno no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && currentPersona.TenantId != template.TenantId)
            {
                return ShiftTemplateResult.Failure("No tiene permisos para modificar esta plantilla de turno");
            }

            // 5. Validate code uniqueness (if changed)
            if (!template.Code.Equals(request.Code, StringComparison.OrdinalIgnoreCase))
            {
                var existingTemplate = await _context.ShiftTemplates
                    .FirstOrDefaultAsync(s => s.TenantId == template.TenantId &&
                                             s.Code.ToLower() == request.Code.ToLower() &&
                                             s.ShiftTemplateId != request.ShiftTemplateId &&
                                             !s.Archived,
                                       cancellationToken);

                if (existingTemplate != null)
                {
                    return ShiftTemplateResult.Failure($"Ya existe una plantilla de turno con el código '{request.Code}' en esta organización");
                }
            }

            // 6. Validate time range
            if (request.StartTime == request.EndTime)
            {
                return ShiftTemplateResult.Failure("La hora de inicio no puede ser igual a la hora de fin");
            }

            // 7. Update the template
            template.Name = request.Name.Trim();
            template.Code = request.Code.Trim().ToUpperInvariant();
            template.StartTime = request.StartTime;
            template.EndTime = request.EndTime;
            template.ExitToleranceMinutes = request.ExitToleranceMinutes;
            template.EntryToleranceMinutes = request.EntryToleranceMinutes;
            template.BreakMinutes = request.BreakMinutes;
            template.IsFlexible = request.IsFlexible;
            template.MinHoursRequired = request.MinHoursRequired;
            template.RateMultiplier = request.RateMultiplier;
            template.IsActive = request.IsActive;
            template.Color = request.Color;
            template.Description = request.Description;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Shift template updated successfully: {ShiftTemplateId}",
                typeof(UpdateShiftTemplateCommandHandler), template.ShiftTemplateId);

            // 8. Prepare response
            var dto = new ShiftTemplateDto
            {
                ShiftTemplateId = template.ShiftTemplateId,
                TenantId = template.TenantId,
                Name = template.Name,
                Code = template.Code,
                StartTime = template.StartTime,
                EndTime = template.EndTime,
                ExitToleranceMinutes = template.ExitToleranceMinutes,
                EntryToleranceMinutes = template.EntryToleranceMinutes,
                BreakMinutes = template.BreakMinutes,
                IsFlexible = template.IsFlexible,
                MinHoursRequired = template.MinHoursRequired,
                RateMultiplier = template.RateMultiplier,
                IsActive = template.IsActive,
                Color = template.Color,
                Description = template.Description,
                Created = template.Created,
                LastModified = template.LastModified
            };

            return ShiftTemplateResult.Success(template.ShiftTemplateId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating shift template {ShiftTemplateId}",
                typeof(UpdateShiftTemplateCommandHandler), request.ShiftTemplateId);
            return ShiftTemplateResult.Failure("Error interno del sistema al actualizar la plantilla de turno");
        }
    }
}
