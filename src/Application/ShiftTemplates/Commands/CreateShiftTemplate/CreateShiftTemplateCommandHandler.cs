using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.ShiftTemplates.Commands.CreateShiftTemplate;

public class CreateShiftTemplateCommandHandler : IRequestHandler<CreateShiftTemplateCommand, ShiftTemplateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateShiftTemplateCommandHandler(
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

    public async Task<ShiftTemplateResult> Handle(CreateShiftTemplateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating shift template with name {Name}", typeof(CreateShiftTemplateCommandHandler), request.Name);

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

            // 2. Validate permissions: Only ADMIN and SUPER_ADMIN can create shift templates
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canCreate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canCreate)
            {
                return ShiftTemplateResult.Failure("Solo administradores pueden crear plantillas de turno");
            }

            // 3. Determine target tenant
            Guid targetTenantId;
            if (currentPersona.TenantId == null)
            {
                // SUPER_ADMIN must specify tenant
                if (!request.TenantId.HasValue)
                {
                    return ShiftTemplateResult.Failure("Debe especificar un TenantId para crear plantillas de turno como usuario global");
                }

                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId.Value && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return ShiftTemplateResult.Failure("El tenant especificado no existe o no está activo");
                }

                targetTenantId = request.TenantId.Value;
            }
            else
            {
                // ADMIN uses their tenant
                targetTenantId = currentPersona.TenantId.Value;
            }

            // 4. Validate that the code doesn't exist in the tenant
            var existingTemplate = await _context.ShiftTemplates
                .FirstOrDefaultAsync(s => s.TenantId == targetTenantId &&
                                         s.Code.ToLower() == request.Code.ToLower() &&
                                         !s.Archived,
                                   cancellationToken);

            if (existingTemplate != null)
            {
                return ShiftTemplateResult.Failure($"Ya existe una plantilla de turno con el código '{request.Code}' en esta organización");
            }

            // 5. Validate time range
            if (request.StartTime == request.EndTime)
            {
                return ShiftTemplateResult.Failure("La hora de inicio no puede ser igual a la hora de fin");
            }

            // 6. Create the shift template
            var newTemplate = new ShiftTemplate
            {
                ShiftTemplateId = Guid.NewGuid(),
                TenantId = targetTenantId,
                Name = request.Name.Trim(),
                Code = request.Code.Trim().ToUpperInvariant(),
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                ExitToleranceMinutes = request.ExitToleranceMinutes,
                EntryToleranceMinutes = request.EntryToleranceMinutes,
                BreakMinutes = request.BreakMinutes,
                IsFlexible = request.IsFlexible,
                MinHoursRequired = request.MinHoursRequired,
                RateMultiplier = request.RateMultiplier,
                Color = request.Color,
                Description = request.Description,
                IsActive = true
            };

            _context.ShiftTemplates.Add(newTemplate);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Shift template created successfully: {ShiftTemplateId} - {Name}",
                typeof(CreateShiftTemplateCommandHandler), newTemplate.ShiftTemplateId, newTemplate.Name);

            // 7. Prepare response
            var dto = new ShiftTemplateDto
            {
                ShiftTemplateId = newTemplate.ShiftTemplateId,
                TenantId = newTemplate.TenantId,
                Name = newTemplate.Name,
                Code = newTemplate.Code,
                StartTime = newTemplate.StartTime,
                EndTime = newTemplate.EndTime,
                ExitToleranceMinutes = newTemplate.ExitToleranceMinutes,
                EntryToleranceMinutes = newTemplate.EntryToleranceMinutes,
                BreakMinutes = newTemplate.BreakMinutes,
                IsFlexible = newTemplate.IsFlexible,
                MinHoursRequired = newTemplate.MinHoursRequired,
                RateMultiplier = newTemplate.RateMultiplier,
                IsActive = newTemplate.IsActive,
                Color = newTemplate.Color,
                Description = newTemplate.Description,
                Created = newTemplate.Created,
                LastModified = newTemplate.LastModified
            };

            return ShiftTemplateResult.Success(newTemplate.ShiftTemplateId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating shift template with name {Name}",
                typeof(CreateShiftTemplateCommandHandler), request.Name);
            return ShiftTemplateResult.Failure("Error interno del sistema al crear la plantilla de turno");
        }
    }
}
