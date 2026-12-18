using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.HourlyRates.Commands.CreateHourlyRate;

public class CreateHourlyRateCommandHandler : IRequestHandler<CreateHourlyRateCommand, HourlyRateResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateHourlyRateCommandHandler(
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

    public async Task<HourlyRateResult> Handle(CreateHourlyRateCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating hourly rate", typeof(CreateHourlyRateCommandHandler));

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

            // 2. Validate permissions: Only ADMIN and SUPER_ADMIN can create hourly rates
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canCreate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canCreate)
            {
                return HourlyRateResult.Failure("Solo administradores pueden crear tarifas por hora");
            }

            // 3. Determine target tenant
            Guid targetTenantId;
            if (currentPersona.TenantId == null)
            {
                // SUPER_ADMIN must specify tenant
                if (!request.TenantId.HasValue)
                {
                    return HourlyRateResult.Failure("Debe especificar un TenantId para crear tarifas como usuario global");
                }

                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId.Value && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return HourlyRateResult.Failure("El tenant especificado no existe o no está activo");
                }

                targetTenantId = request.TenantId.Value;
            }
            else
            {
                targetTenantId = currentPersona.TenantId.Value;
            }

            // 4. Validate GroupId if provided
            string? groupName = null;
            if (request.GroupId.HasValue)
            {
                var group = await _context.Groups
                    .FirstOrDefaultAsync(g => g.GroupId == request.GroupId.Value &&
                                             g.TenantId == targetTenantId &&
                                             !g.Archived, cancellationToken);
                if (group == null)
                {
                    return HourlyRateResult.Failure("El grupo especificado no existe o no pertenece a esta organización");
                }
                groupName = group.Name;
            }

            // 5. Validate EmployeeCategoryId if provided
            string? employeeCategoryName = null;
            string? employeeCategoryCode = null;
            if (request.EmployeeCategoryId.HasValue)
            {
                var category = await _context.EmployeeCategories
                    .FirstOrDefaultAsync(ec => ec.EmployeeCategoryId == request.EmployeeCategoryId.Value &&
                                              ec.TenantId == targetTenantId &&
                                              !ec.Archived, cancellationToken);
                if (category == null)
                {
                    return HourlyRateResult.Failure("La categoría especificada no existe o no pertenece a esta organización");
                }
                employeeCategoryName = category.Name;
                employeeCategoryCode = category.Code;
            }

            // 6. Validate PersonaId if provided
            string? personaFullName = null;
            if (request.PersonaId.HasValue)
            {
                var persona = await _context.Personas
                    .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId.Value &&
                                             p.TenantId == targetTenantId &&
                                             !p.Archived, cancellationToken);
                if (persona == null)
                {
                    return HourlyRateResult.Failure("La persona especificada no existe o no pertenece a esta organización");
                }
                personaFullName = $"{persona.FirstName} {persona.LastName}";
            }

            // 8. Create the hourly rate
            var newRate = new HourlyRate
            {
                HourlyRateId = Guid.NewGuid(),
                TenantId = targetTenantId,
                GroupId = request.GroupId,
                EmployeeCategoryId = request.EmployeeCategoryId,
                PersonaId = request.PersonaId,
                RateType = request.RateType,
                RatePerHour = request.RatePerHour,
                Currency = request.Currency.ToUpperInvariant(),
                EffectiveFrom = request.EffectiveFrom,
                EffectiveTo = request.EffectiveTo,
                OvertimeAfterMinutes = request.OvertimeAfterMinutes,
                OvertimeMultiplier = request.OvertimeMultiplier,
                Description = request.Description,
                IsActive = true
            };

            _context.HourlyRates.Add(newRate);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Hourly rate created successfully: {HourlyRateId}",
                typeof(CreateHourlyRateCommandHandler), newRate.HourlyRateId);

            // 9. Prepare response
            var dto = new HourlyRateDto
            {
                HourlyRateId = newRate.HourlyRateId,
                TenantId = newRate.TenantId,
                GroupId = newRate.GroupId,
                GroupName = groupName,
                EmployeeCategoryId = newRate.EmployeeCategoryId,
                EmployeeCategoryName = employeeCategoryName,
                EmployeeCategoryCode = employeeCategoryCode,
                PersonaId = newRate.PersonaId,
                PersonaFullName = personaFullName,
                RateType = newRate.RateType,
                RatePerHour = newRate.RatePerHour,
                Currency = newRate.Currency,
                EffectiveFrom = newRate.EffectiveFrom,
                EffectiveTo = newRate.EffectiveTo,
                OvertimeAfterMinutes = newRate.OvertimeAfterMinutes,
                OvertimeMultiplier = newRate.OvertimeMultiplier,
                IsActive = newRate.IsActive,
                Description = newRate.Description,
                ScopeLevel = newRate.GetScopeLevel(),
                Created = newRate.Created,
                LastModified = newRate.LastModified
            };

            return HourlyRateResult.Success(newRate.HourlyRateId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating hourly rate", typeof(CreateHourlyRateCommandHandler));
            return HourlyRateResult.Failure("Error interno del sistema al crear la tarifa por hora");
        }
    }
}
