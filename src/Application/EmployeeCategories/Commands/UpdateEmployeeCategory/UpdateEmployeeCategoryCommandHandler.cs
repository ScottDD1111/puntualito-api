using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.UpdateEmployeeCategory;

public class UpdateEmployeeCategoryCommandHandler : IRequestHandler<UpdateEmployeeCategoryCommand, EmployeeCategoryResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public UpdateEmployeeCategoryCommandHandler(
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

    public async Task<EmployeeCategoryResult> Handle(UpdateEmployeeCategoryCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Updating employee category: {EmployeeCategoryId}",
                typeof(UpdateEmployeeCategoryCommandHandler), request.EmployeeCategoryId);

            // 1. Validate authentication
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return EmployeeCategoryResult.Failure("Usuario no autenticado");
            }

            var currentPersona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == currentUserGuid, cancellationToken);

            if (currentPersona == null)
            {
                return EmployeeCategoryResult.Failure("Usuario actual no encontrado");
            }

            // 2. Validate permissions
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canUpdate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canUpdate)
            {
                return EmployeeCategoryResult.Failure("Solo administradores pueden actualizar categorías de empleados");
            }

            // 3. Find the category
            var category = await _context.EmployeeCategories
                .Include(ec => ec.Personas.Where(p => !p.Archived))
                .Include(ec => ec.HourlyRates.Where(hr => !hr.Archived))
                .FirstOrDefaultAsync(ec => ec.EmployeeCategoryId == request.EmployeeCategoryId && !ec.Archived, cancellationToken);

            if (category == null)
            {
                return EmployeeCategoryResult.Failure("Categoría no encontrada");
            }

            // 4. Validate tenant access
            if (currentPersona.TenantId != null && category.TenantId != currentPersona.TenantId)
            {
                return EmployeeCategoryResult.Failure("No tiene permisos para modificar esta categoría");
            }

            // 5. Check for duplicate code (if changed)
            var newCode = request.Code.ToUpperInvariant();
            if (newCode != category.Code)
            {
                var existingCode = await _context.EmployeeCategories
                    .AnyAsync(ec => ec.TenantId == category.TenantId &&
                                   ec.Code == newCode &&
                                   ec.EmployeeCategoryId != request.EmployeeCategoryId &&
                                   !ec.Archived, cancellationToken);

                if (existingCode)
                {
                    return EmployeeCategoryResult.Failure($"Ya existe una categoría con el código '{request.Code}' en esta organización");
                }
            }

            // 6. Update the category
            category.Name = request.Name.Trim();
            category.Code = newCode;
            category.Description = request.Description?.Trim();
            category.Level = request.Level;
            category.Color = request.Color?.ToUpperInvariant();
            category.IsActive = request.IsActive;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Employee category updated successfully: {EmployeeCategoryId}",
                typeof(UpdateEmployeeCategoryCommandHandler), category.EmployeeCategoryId);

            // 7. Prepare response
            var dto = new EmployeeCategoryDto
            {
                EmployeeCategoryId = category.EmployeeCategoryId,
                TenantId = category.TenantId,
                Name = category.Name,
                Code = category.Code,
                Description = category.Description,
                Level = category.Level,
                Color = category.Color,
                IsActive = category.IsActive,
                PersonasCount = category.Personas.Count,
                HourlyRatesCount = category.HourlyRates.Count,
                Created = category.Created,
                LastModified = category.LastModified
            };

            return EmployeeCategoryResult.Success(category.EmployeeCategoryId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating employee category", typeof(UpdateEmployeeCategoryCommandHandler));
            return EmployeeCategoryResult.Failure("Error interno del sistema al actualizar la categoría de empleados");
        }
    }
}
