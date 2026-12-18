using FluentValidation;
using CleanArchitecture.Domain.Extensions;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;

public class CreateCustomRoleCommandValidator : AbstractValidator<CreateCustomRoleCommand>
{
    public CreateCustomRoleCommandValidator()
    {
        RuleFor(x => x.RoleKey)
            .NotEmpty().WithMessage("RoleKey es requerido")
            .MaximumLength(20).WithMessage("RoleKey no puede exceder 20 caracteres")
            .Matches("^[A-Z_]+$").WithMessage("RoleKey solo puede contener letras mayúsculas y guiones bajos");
            
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name es requerido")
            .MaximumLength(100).WithMessage("Name no puede exceder 100 caracteres");
            
        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("Description no puede exceder 500 caracteres");
            
        RuleFor(x => x.RoleLevel)
            .GreaterThan(0).WithMessage("RoleLevel debe ser mayor a 0")
            .LessThanOrEqualTo(10).WithMessage("RoleLevel no puede exceder 10");

        RuleFor(x => x.TenantScope)
            .IsInEnum()
            .WithMessage($"TenantScope debe ser uno de: {string.Join(", ", TenantScopeExtensions.GetAllValues())}");
            
        RuleFor(x => x.ExpiresAt)
            .GreaterThan(DateTime.UtcNow)
            .When(x => x.ExpiresAt.HasValue)
            .WithMessage("ExpiresAt debe ser una fecha futura");
    }
}
