using CleanArchitecture.Domain.Enums;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Exceptions;

namespace CleanArchitecture.Application.Features.Groups.Queries.GetAvailableModes;

public record GetAvailableModesQuery : IRequest<GetAvailableModesResult>;

public class GetAvailableModesResult
{
    public bool Success { get; set; }
    public List<string> Modes { get; set; } = new();
    public int Count { get; set; }
    public string? ErrorMessage { get; set; }

    public static GetAvailableModesResult SuccessResult(List<string> modes)
    {
        return new GetAvailableModesResult
        {
            Success = true,
            Modes = modes,
            Count = modes.Count
        };
    }

    public static GetAvailableModesResult FailureResult(string errorMessage)
    {
        return new GetAvailableModesResult
        {
            Success = false,
            ErrorMessage = errorMessage
        };
    }
}

public class GetAvailableModesQueryHandler : IRequestHandler<GetAvailableModesQuery, GetAvailableModesResult>
{
    private readonly IGroupModeService _groupModeService;
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUser;
    private readonly IFeatureFlagService _featureFlags;

    public GetAvailableModesQueryHandler(
        IGroupModeService groupModeService,
        IApplicationDbContext context,
        IUser currentUser,
        IFeatureFlagService featureFlags)
    {
        _groupModeService = groupModeService;
        _context = context;
        _currentUser = currentUser;
        _featureFlags = featureFlags;
    }

    public async Task<GetAvailableModesResult> Handle(GetAvailableModesQuery request, CancellationToken cancellationToken)
    {
        try
        {
            // Validar usuario autenticado
            if (string.IsNullOrEmpty(_currentUser.PersonaId))
            {
                return GetAvailableModesResult.FailureResult("Usuario no autenticado");
            }

            if (!Guid.TryParse(_currentUser.PersonaId, out var currentUserGuid))
            {
                return GetAvailableModesResult.FailureResult("ID de usuario inválido");
            }

            // Obtener información del usuario desde la base de datos
            var currentUserInfo = await _context.Personas
                .FirstOrDefaultAsync(u => u.PersonaId == currentUserGuid, cancellationToken);

            if (currentUserInfo == null)
            {
                return GetAvailableModesResult.FailureResult("Usuario autenticado no encontrado");
            }

            if (!currentUserInfo.TenantId.HasValue)
            {
                return GetAvailableModesResult.FailureResult("El usuario no tiene un tenant asignado");
            }

            // Obtener modos habilitados para el tenant
            var availableModes = await _groupModeService.GetEnabledTenantModesAsync(
                currentUserInfo.TenantId.Value,
                cancellationToken);

            // SUPERVISOR_ASSISTED no se ofrece si la empresa no tiene la feature.
            //
            // Importa que se filtre aca y no solo en el marcaje: esta lista es la que usa
            // la pantalla de configuracion de grupos. Si el modo apareciera, un admin
            // podria asignarlo a un grupo y recien se enteraria al intentar fichar, con
            // las personas de ese grupo ya sin forma de marcar.
            if (!await _featureFlags.IsEnabledAsync(
                    currentUserInfo.TenantId.Value, TenantFeature.SupervisorMode, cancellationToken))
            {
                availableModes = availableModes
                    .Where(m => !string.Equals(m, "SUPERVISOR_ASSISTED", StringComparison.Ordinal))
                    .ToList();
            }

            return GetAvailableModesResult.SuccessResult(availableModes);
        }
        catch (Exception ex)
        {
            return GetAvailableModesResult.FailureResult($"Error obteniendo modos disponibles: {ex.Message}");
        }
    }
}
