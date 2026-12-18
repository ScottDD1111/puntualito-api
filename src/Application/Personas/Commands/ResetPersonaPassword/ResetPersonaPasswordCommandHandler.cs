using CleanArchitecture.Application.Common.Interfaces;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaPassword;

public class ResetPersonaPasswordCommandHandler : IRequestHandler<ResetPersonaPasswordCommand, ResetPersonaPasswordResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;
    private readonly IAppLogger _logger;
    private readonly IRolePermissionService _permissionService;

    public ResetPersonaPasswordCommandHandler(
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

    public async Task<ResetPersonaPasswordResult> Handle(ResetPersonaPasswordCommand request, CancellationToken cancellationToken)
    {
        try
        {
            // 1. Get current user and validate permissions
            var currentUserId = _currentUserService.PersonaId;
            if (string.IsNullOrEmpty(currentUserId) || !Guid.TryParse(currentUserId, out var currentUserGuid))
            {
                return ResetPersonaPasswordResult.Failure("Usuario no autenticado");
            }

            // Only SUPER_ADMIN and ADMIN can reset passwords
            if (!await _permissionService.HasAnyRoleAsync(currentUserGuid, "SUPER_ADMIN", "ADMIN"))
            {
                return ResetPersonaPasswordResult.Failure("No tiene permisos para resetear contraseñas");
            }

            // 2. Get persona
            var persona = await _context.Personas
                .FirstOrDefaultAsync(p => p.PersonaId == request.PersonaId, cancellationToken);

            if (persona == null)
            {
                return ResetPersonaPasswordResult.Failure("Persona no encontrada");
            }

            // 3. Check if persona has credentials
            if (!persona.HasCredentials)
            {
                return ResetPersonaPasswordResult.Failure("Esta persona no tiene credenciales de acceso configuradas");
            }

            // 4. Generate or use provided password
            string newPassword;
            string? tempPasswordToReturn = null;

            if (string.IsNullOrEmpty(request.NewPassword))
            {
                // Generate a temporary password
                newPassword = GenerateTempPassword();
                tempPasswordToReturn = newPassword;
            }
            else
            {
                newPassword = request.NewPassword;
            }

            // 5. Hash and update password
            var (hash, salt) = HashPassword(newPassword);
            persona.PasswordHash = hash;
            persona.PasswordSalt = salt;

            // 6. Mark that password change is required on next login (if specified)
            // Note: This would require adding a RequirePasswordChange field to Persona entity
            // For now, we'll log this intent

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Password reset for persona: {PersonaId} by user: {CurrentUserId}. Reason: {Reason}",
                typeof(ResetPersonaPasswordCommandHandler),
                request.PersonaId,
                currentUserGuid,
                request.Reason ?? "No especificado");

            return ResetPersonaPasswordResult.Success(request.PersonaId, tempPasswordToReturn);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password for persona: {PersonaId}",
                typeof(ResetPersonaPasswordCommandHandler), request.PersonaId);
            return ResetPersonaPasswordResult.Failure("Error interno del sistema al resetear la contraseña");
        }
    }

    private static string GenerateTempPassword()
    {
        // Generate a random 12-character password
        const string chars = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789!@#$%";
        var random = new Random();
        var password = new char[12];

        for (int i = 0; i < password.Length; i++)
        {
            password[i] = chars[random.Next(chars.Length)];
        }

        return new string(password);
    }

    private static (string hash, string salt) HashPassword(string password)
    {
        // Use SHA256 to match the login's VerifyPassword method
        using var sha256 = SHA256.Create();

        // Generate random salt
        var saltBytes = new byte[32];
        using (var rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(saltBytes);
        }
        var salt = Convert.ToBase64String(saltBytes);

        // Hash password with salt
        var saltedPassword = password + salt;
        var bytes = Encoding.UTF8.GetBytes(saltedPassword);
        var hash = Convert.ToBase64String(sha256.ComputeHash(bytes));

        return (hash, salt);
    }
}
