using CleanArchitecture.Application.AuditLogs.Dtos;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Domain.Entities;

namespace CleanArchitecture.Application.AuditLogs.Queries.GetAuditLogs;

public record GetAuditLogDetailsQuery : IRequest<AuditLogDetailsDto>
{
    public Guid LogId { get; init; }
}

public class GetAuditLogDetailsQueryHandler : IRequestHandler<GetAuditLogDetailsQuery, AuditLogDetailsDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IRolePermissionService _permissionService;

    public GetAuditLogDetailsQueryHandler(
        IApplicationDbContext context,
        IUser currentUser,
        IRolePermissionService permissionService)
    {
        _context = context;
        _currentUser = currentUser;
        _permissionService = permissionService;
    }

    public async Task<AuditLogDetailsDto> Handle(GetAuditLogDetailsQuery request, CancellationToken cancellationToken)
    {
        // Validar SUPER_ADMIN
        if (string.IsNullOrEmpty(_currentUser.PersonaId) || !Guid.TryParse(_currentUser.PersonaId, out var currentUserGuid))
        {
            throw new UnauthorizedAccessException("Usuario no autenticado");
        }

        if (!await _permissionService.HasRoleAsync(currentUserGuid, "SUPER_ADMIN"))
        {
            throw new UnauthorizedAccessException("Solo los SUPER_ADMIN pueden acceder a los logs de auditoría");
        }

        var log = await _context.AuditLogs
            .FirstOrDefaultAsync(a => a.LogId == request.LogId, cancellationToken);

        if (log == null)
        {
            throw new NotFoundException(nameof(AuditLog), request.LogId.ToString());
        }

        // Obtener datos relacionados
        var tenant = await _context.Tenants
            .FirstOrDefaultAsync(t => t.TenantId == log.TenantId, cancellationToken);

        string? userEmail = null;
        string? userFullName = null;
        if (log.PersonaId.HasValue)
        {
            var user = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == log.PersonaId.Value, cancellationToken);
            if (user != null)
            {
                userEmail = user.Email;
                userFullName = $"{user.FirstName} {user.LastName}".Trim();
            }
        }

        string? personFullName = null;
        if (log.PersonaId.HasValue)
        {
            var person = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == log.PersonaId.Value, cancellationToken);
            if (person != null)
            {
                personFullName = $"{person.FirstName} {person.LastName}".Trim();
            }
        }

        return new AuditLogDetailsDto
        {
            LogId = log.LogId,
            TenantId = log.TenantId,
            TenantName = tenant?.Name,
            
            UserId = log.PersonaId,
            UserEmail = userEmail,
            UserFullName = userFullName,
            
            PersonId = log.PersonaId,
            PersonFullName = personFullName,
            
            LogLevel = log.LogLevel.ToString(),
            EventType = log.EventType.ToString(),
            Success = log.Success,
            DurationMs = log.DurationMs,
            
            Action = log.Action,
            EntityType = log.EntityType,
            EntityId = log.EntityId,
            
            IpAddress = log.IpAddress,
            UserAgent = log.UserAgent,
            OldValues = log.OldValues,
            NewValues = log.NewValues,
            AdditionalData = log.AdditionalData,
            Timestamp = log.Timestamp
        };
    }
}
