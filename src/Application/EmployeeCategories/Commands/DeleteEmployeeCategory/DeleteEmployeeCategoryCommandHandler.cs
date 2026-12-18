using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.DeleteEmployeeCategory;

public class DeleteEmployeeCategoryCommandHandler : IRequestHandler<DeleteEmployeeCategoryCommand, EmployeeCategoryResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeleteEmployeeCategoryCommandHandler(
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

    public async Task<EmployeeCategoryResult> Handle(DeleteEmployeeCategoryCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Deleting employee category: {EmployeeCategoryId}",
                typeof(DeleteEmployeeCategoryCommandHandler), request.EmployeeCategoryId);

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
            var canDelete = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canDelete)
            {
                return EmployeeCategoryResult.Failure("Solo administradores pueden eliminar categorías de empleados");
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
                return EmployeeCategoryResult.Failure("No tiene permisos para eliminar esta categoría");
            }

            // 5. Check if category is in use
            if (category.Personas.Any())
            {
                return EmployeeCategoryResult.Failure($"No se puede eliminar la categoría porque tiene {category.Personas.Count} persona(s) asignada(s)");
            }

            if (category.HourlyRates.Any())
            {
                return EmployeeCategoryResult.Failure($"No se puede eliminar la categoría porque tiene {category.HourlyRates.Count} tarifa(s) asociada(s)");
            }

            // 6. Soft delete
            category.Archived = true;
            category.IsActive = false;

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Employee category deleted successfully: {EmployeeCategoryId}",
                typeof(DeleteEmployeeCategoryCommandHandler), category.EmployeeCategoryId);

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
                PersonasCount = 0,
                HourlyRatesCount = 0,
                Created = category.Created,
                LastModified = category.LastModified
            };

            return EmployeeCategoryResult.Success(category.EmployeeCategoryId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting employee category", typeof(DeleteEmployeeCategoryCommandHandler));
            return EmployeeCategoryResult.Failure("Error interno del sistema al eliminar la categoría de empleados");
        }
    }
}
