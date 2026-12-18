using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Features.GroupTypes.Commands.CreateGroupTypeDefinition;

public class CreateGroupTypeDefinitionCommandValidator : AbstractValidator<CreateGroupTypeDefinitionCommand>
{
    private readonly IApplicationDbContext _context;
    private readonly IUser _currentUserService;

    public CreateGroupTypeDefinitionCommandValidator(IApplicationDbContext context, IUser currentUserService)
    {
        _context = context;
        _currentUserService = currentUserService;

        RuleFor(x => x.TypeKey)
            .NotEmpty()
            .WithMessage("La clave del tipo es requerida")
            .MaximumLength(50)
            .WithMessage("La clave no puede exceder 50 caracteres")
            .Matches(@"^[A-Z_]+$")
            .WithMessage("La clave solo puede contener letras mayúsculas y guiones bajos")
            .MustAsync(BeUniqueTypeKey)
            .WithMessage("Ya existe un tipo de grupo con esta clave en su organización");

        RuleFor(x => x.DisplayName)
            .NotEmpty()
            .WithMessage("El nombre es requerido")
            .MaximumLength(100)
            .WithMessage("El nombre no puede exceder 100 caracteres");

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .WithMessage("La descripción no puede exceder 500 caracteres")
            .When(x => !string.IsNullOrEmpty(x.Description));

        RuleFor(x => x.Color)
            .Matches(@"^#[0-9A-Fa-f]{6}$")
            .WithMessage("El color debe ser un código hexadecimal válido (ej: #3B82F6)")
            .When(x => !string.IsNullOrEmpty(x.Color));

        RuleFor(x => x.Icon)
            .MaximumLength(50)
            .WithMessage("El ícono no puede exceder 50 caracteres")
            .When(x => !string.IsNullOrEmpty(x.Icon));
    }

    private async Task<bool> BeUniqueTypeKey(CreateGroupTypeDefinitionCommand command, string typeKey, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.PersonaId;
        if (string.IsNullOrEmpty(currentUserId))
            return false;

        var currentUser = await _context.Personas
            .FirstOrDefaultAsync(u => u.PersonaId.ToString() == currentUserId, cancellationToken);

        if (currentUser == null)
            return false;

        var existingType = await _context.GroupTypeDefinitions
            .FirstOrDefaultAsync(gt => gt.TenantId == currentUser.TenantId &&
                                      gt.TypeKey == typeKey, cancellationToken);

        return existingType == null;
    }
}
