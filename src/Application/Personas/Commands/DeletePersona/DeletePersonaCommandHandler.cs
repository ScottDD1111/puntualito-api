using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Application.Personas.Commands.DeletePersona;

public class DeletePersonaCommandHandler : IRequestHandler<DeletePersonaCommand, DeletePersonaResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public DeletePersonaCommandHandler(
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

    public async Task<DeletePersonaResult> Handle(DeletePersonaCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Get current user
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return DeletePersonaResult.Failure("Usuario no autenticado");
            }

            // 2. Validate permissions
            if (!await _permissionService.HasAnyRoleAsync(currentUserGuid, "SUPER_ADMIN", "ADMIN", "DIRECTOR"))
            {
                return DeletePersonaResult.Failure("No tiene permisos para eliminar personas");
            }

            // 3. Get persona to delete
            var persona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

            if (persona == null)
            {
                return DeletePersonaResult.Failure("Persona no encontrada");
            }

            // 4. Check if persona is a Director or Leader of any group
            var isDirectorOfGroup = await _context.Groups
                .AnyAsync(g => g.DirectorPersonaId == request.PersonaId, cancellationToken);

            var isLeaderOfGroup = await _context.Groups
                .AnyAsync(g => g.LeaderPersonaId == request.PersonaId, cancellationToken);

            if (isDirectorOfGroup || isLeaderOfGroup)
            {
                return DeletePersonaResult.Failure("No se puede eliminar una persona que es director o líder de un grupo. Primero reasigne el rol.");
            }

            // 5. Perform delete
            if (request.HardDelete)
            {
                // Hard delete - remove from database
                _context.Personas.Remove(persona);
                _logger.LogInformation("Persona hard deleted: {PersonaId}", typeof(DeletePersonaCommandHandler), request.PersonaId);
            }
            else
            {
                // Soft delete - set IsActive to false
                persona.IsActive = false;
                persona.TerminationDate = DateOnly.FromDateTime(DateTime.Today);
                _logger.LogInformation("Persona soft deleted: {PersonaId}", typeof(DeletePersonaCommandHandler), request.PersonaId);
            }

            await _context.SaveChangesAsync(cancellationToken);

            return DeletePersonaResult.Success(request.PersonaId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting persona: {PersonaId}", typeof(DeletePersonaCommandHandler), request.PersonaId);
            return DeletePersonaResult.Failure("Error interno del sistema al eliminar la persona");
        }
    }
}
