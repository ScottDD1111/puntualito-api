using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.CreateEmployeeCategory;

public class CreateEmployeeCategoryCommandHandler : IRequestHandler<CreateEmployeeCategoryCommand, EmployeeCategoryResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public CreateEmployeeCategoryCommandHandler(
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

    public async Task<EmployeeCategoryResult> Handle(CreateEmployeeCategoryCommand request, CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogInformation("Creating employee category", typeof(CreateEmployeeCategoryCommandHandler));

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

            // 2. Validate permissions: Only ADMIN and SUPER_ADMIN can create categories
            var userRoles = await _permissionService.GetUserActiveRolesAsync(currentUserGuid);
            var canCreate = userRoles.Contains("ADMIN") || userRoles.Contains("SUPER_ADMIN");

            if (!canCreate)
            {
                return EmployeeCategoryResult.Failure("Solo administradores pueden crear categorías de empleados");
            }

            // 3. Determine target tenant
            Guid targetTenantId;
            if (currentPersona.TenantId == null)
            {
                // SUPER_ADMIN must specify tenant
                if (!request.TenantId.HasValue)
                {
                    return EmployeeCategoryResult.Failure("Debe especificar un TenantId para crear categorías como usuario global");
                }

                var targetTenant = await _context.Tenants
                    .FirstOrDefaultAsync(t => t.TenantId == request.TenantId.Value && t.IsActive, cancellationToken);

                if (targetTenant == null)
                {
                    return EmployeeCategoryResult.Failure("El tenant especificado no existe o no está activo");
                }

                targetTenantId = request.TenantId.Value;
            }
            else
            {
                targetTenantId = currentPersona.TenantId.Value;
            }

            // 4. Check for duplicate code
            var existingCode = await _context.EmployeeCategories
                .AnyAsync(ec => ec.TenantId == targetTenantId &&
                               ec.Code == request.Code.ToUpperInvariant() &&
                               !ec.Archived, cancellationToken);

            if (existingCode)
            {
                return EmployeeCategoryResult.Failure($"Ya existe una categoría con el código '{request.Code}' en esta organización");
            }

            // 5. Create the category
            var newCategory = new EmployeeCategory
            {
                EmployeeCategoryId = Guid.NewGuid(),
                TenantId = targetTenantId,
                Name = request.Name.Trim(),
                Code = request.Code.ToUpperInvariant(),
                Description = request.Description?.Trim(),
                Level = request.Level,
                Color = request.Color?.ToUpperInvariant(),
                IsActive = true
            };

            _context.EmployeeCategories.Add(newCategory);
            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Employee category created successfully: {EmployeeCategoryId}",
                typeof(CreateEmployeeCategoryCommandHandler), newCategory.EmployeeCategoryId);

            // 6. Prepare response
            var dto = new EmployeeCategoryDto
            {
                EmployeeCategoryId = newCategory.EmployeeCategoryId,
                TenantId = newCategory.TenantId,
                Name = newCategory.Name,
                Code = newCategory.Code,
                Description = newCategory.Description,
                Level = newCategory.Level,
                Color = newCategory.Color,
                IsActive = newCategory.IsActive,
                PersonasCount = 0,
                HourlyRatesCount = 0,
                Created = newCategory.Created,
                LastModified = newCategory.LastModified
            };

            return EmployeeCategoryResult.Success(newCategory.EmployeeCategoryId, dto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating employee category", typeof(CreateEmployeeCategoryCommandHandler));
            return EmployeeCategoryResult.Failure("Error interno del sistema al crear la categoría de empleados");
        }
    }
}
