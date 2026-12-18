using FluentValidation;

namespace CleanArchitecture.Application.EmployeeCategories.Commands.UpdateEmployeeCategory;

public class UpdateEmployeeCategoryCommandValidator : AbstractValidator<UpdateEmployeeCategoryCommand>
{
    public UpdateEmployeeCategoryCommandValidator()
    {
        RuleFor(x => x.EmployeeCategoryId)
            .NotEmpty().WithMessage("El ID de categoría es requerido");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("El nombre es requerido")
            .MaximumLength(100).WithMessage("El nombre no puede exceder 100 caracteres");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("El código es requerido")
            .MaximumLength(20).WithMessage("El código no puede exceder 20 caracteres")
            .Matches("^[A-Z0-9_-]+$").WithMessage("El código solo puede contener letras mayúsculas, números, guiones y guiones bajos");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithMessage("La descripción no puede exceder 500 caracteres");

        RuleFor(x => x.Level)
            .GreaterThanOrEqualTo(1).WithMessage("El nivel debe ser mayor o igual a 1")
            .LessThanOrEqualTo(100).WithMessage("El nivel no puede ser mayor a 100");

        RuleFor(x => x.Color)
            .Matches("^#[0-9A-Fa-f]{6}$").When(x => !string.IsNullOrEmpty(x.Color))
            .WithMessage("El color debe estar en formato hexadecimal (#RRGGBB)");
    }
}
