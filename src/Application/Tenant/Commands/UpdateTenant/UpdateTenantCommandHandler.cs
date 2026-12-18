using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.Tenants.Commands.UpdateTenant;

public class UpdateTenantCommandHandler : IRequestHandler<UpdateTenantCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IRolePermissionService _permissionService;
    private readonly IUser _currentUserService;

    public UpdateTenantCommandHandler(
        IApplicationDbContext context,
        IRolePermissionService permissionService,
        IUser currentUserService)
    {
        _context = context;
        _permissionService = permissionService;
        _currentUserService = currentUserService;
    }

    public async Task Handle(UpdateTenantCommand request, CancellationToken cancellationToken)
    {
        await ValidatePermissionsAsync();

        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.TenantId == request.TenantId, cancellationToken);

        if (tenant == null)
        {
            throw new Exception();
        }

        tenant.Name = request.Data.Name;
        tenant.Industry = request.Data.Industry;
        tenant.Timezone = request.Data.Timezone;
        tenant.MaxUsers = request.Data.MaxUsers;
        tenant.MaxPersons = request.Data.MaxPersons;
        tenant.IsActive = request.Data.IsActive;

        // Overtime policy (only update if provided)
        if (request.Data.OvertimeEnabled.HasValue)
            tenant.OvertimeEnabled = request.Data.OvertimeEnabled.Value;
        if (request.Data.OvertimeRoundingMinutes.HasValue)
            tenant.OvertimeRoundingMinutes = request.Data.OvertimeRoundingMinutes.Value;
        if (request.Data.OvertimeRoundingMode.HasValue)
            tenant.OvertimeRoundingMode = request.Data.OvertimeRoundingMode.Value;
        if (request.Data.OvertimeMinimumMinutes.HasValue)
            tenant.OvertimeMinimumMinutes = request.Data.OvertimeMinimumMinutes.Value;
        if (request.Data.OvertimeRequiresApproval.HasValue)
            tenant.OvertimeRequiresApproval = request.Data.OvertimeRequiresApproval.Value;
        if (request.Data.OvertimeAutoApproveThresholdMinutes.HasValue)
            tenant.OvertimeAutoApproveThresholdMinutes = request.Data.OvertimeAutoApproveThresholdMinutes.Value;
        if (request.Data.OvertimePaymentMode.HasValue)
            tenant.OvertimePaymentMode = request.Data.OvertimePaymentMode.Value;

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task ValidatePermissionsAsync()
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var userGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        var user = await _context.Personas
            .Include(u => u.PersonaRoles!)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.PersonaId == userGuid);

        if (user == null)
        {
            throw new UnauthorizedAccessException("Usuario no encontrado");
        }

        var isSuperAdmin = user.PersonaRoles != null && user.PersonaRoles
            .Any(ur => ur.IsActive &&
                      !ur.IsExpired() &&
                      ur.Role != null &&
                      ur.Role.RoleKey == "SUPER_ADMIN");

        if (!isSuperAdmin)
        {
            throw new UnauthorizedAccessException("No puedes editar este tenant, no eres super admin");
        }
    }
}
