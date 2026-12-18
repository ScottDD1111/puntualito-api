using FluentValidation;
using CleanArchitecture.Domain.Helpers;

namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

public class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(x => x.TenantCode)
            .NotEmpty()
            .WithMessage("Código del tenant es requerido")
            .Length(3, 20)
            .WithMessage("Código del tenant debe tener entre 3 y 20 caracteres")
            .Matches("^[A-Z0-9_]+$")
            .WithMessage("Código del tenant solo puede contener letras mayúsculas, números y guiones bajos");

        RuleFor(x => x.Name)
            .NotEmpty()
            .WithMessage("Nombre de la organización es requerido")
            .Length(2, 200)
            .WithMessage("Nombre debe tener entre 2 y 200 caracteres");

        RuleFor(x => x.Industry)
            .IsInEnum()
            .WithMessage("Tipo de industria inválido");

        RuleFor(x => x.Timezone)
            .NotEmpty()
            .WithMessage("Zona horaria es requerida")
            .Must(BeValidTimezone)
            .WithMessage("Zona horaria inválida");

        RuleFor(x => x.MaxUsers)
            .GreaterThan(0)
            .WithMessage("Máximo de usuarios debe ser mayor a 0")
            .LessThanOrEqualTo(10000)
            .WithMessage("Máximo de usuarios no puede exceder 10,000");

        RuleFor(x => x.MaxPersons)
            .GreaterThan(0)
            .WithMessage("Máximo de personas debe ser mayor a 0")
            .LessThanOrEqualTo(50000)
            .WithMessage("Máximo de personas no puede exceder 50,000");

        RuleFor(x => x.AdminEmail)
            .NotEmpty()
            .WithMessage("Email del administrador es requerido")
            .EmailAddress()
            .WithMessage("Email del administrador debe ser válido")
            .MaximumLength(100)
            .WithMessage("Email no puede exceder 100 caracteres");

        RuleFor(x => x.AdminFirstName)
            .NotEmpty()
            .WithMessage("Nombre del administrador es requerido")
            .Length(2, 100)
            .WithMessage("Nombre debe tener entre 2 y 100 caracteres");

        RuleFor(x => x.AdminLastName)
            .NotEmpty()
            .WithMessage("Apellido del administrador es requerido")
            .Length(2, 100)
            .WithMessage("Apellido debe tener entre 2 y 100 caracteres");

        RuleFor(x => x.AdminPassword)
            .NotEmpty()
            .WithMessage("Contraseña del administrador es requerida")
            .MinimumLength(8)
            .WithMessage("Contraseña debe tener al menos 8 caracteres")
            .Must(BeStrongPassword)
            .WithMessage("Contraseña debe contener al menos una mayúscula, una minúscula, un número y un carácter especial");

        RuleFor(x => x.EnabledModes)
            .NotEmpty()
            .WithMessage("Debe habilitar al menos un modo")
            .Must(BeValidModes)
            .WithMessage("Modos inválidos especificados");
    }

    /// <summary>
    /// Que la zona exista DE VERDAD.
    ///
    /// ANTES TENIA UN FALLBACK PERMISIVO: si el lookup fallaba, aceptaba cualquier cosa que
    /// EMPEZARA con "America/", "Europe/" o "Asia/". Con ese criterio "America/Nonexistent"
    /// pasaba la validacion, y es justo el typo que hay que atajar: una zona que no resuelve
    /// hace que toda la empresa calcule sus horas en UTC.
    ///
    /// El fallback probablemente era un workaround para entornos donde los ids IANA no
    /// resuelven. Ya no hace falta: TryFindSystemTimeZoneById acepta ids IANA Y de Windows en
    /// cualquier plataforma desde .NET 6, y si este entorno no resolviera IANA el producto
    /// entero ya estaria roto —cada marca caeria a UTC— asi que claramente los resuelve.
    ///
    /// El criterio vive en el helper del dominio y es el MISMO que usan el validador de
    /// dispositivos y los cinco caminos de marcaje. Una sola definicion de "zona valida".
    /// </summary>
    private static bool BeValidTimezone(string timezone) =>
        HoraLocalDelTenant.EsZonaReconocida(timezone);

    private static bool BeStrongPassword(string password)
    {
        if (string.IsNullOrEmpty(password)) return false;
        
        bool hasUpper = password.Any(char.IsUpper);
        bool hasLower = password.Any(char.IsLower);
        bool hasDigit = password.Any(char.IsDigit);
        bool hasSpecial = password.Any(c => !char.IsLetterOrDigit(c));
        
        return hasUpper && hasLower && hasDigit && hasSpecial;
    }

    private static bool BeValidModes(List<string> modes)
    {
        var validModes = new[] { "SELF_SERVICE", "SUPERVISOR_ASSISTED", "KIOSK_MODE", "QR_MODE" };
        return modes.All(mode => validModes.Contains(mode));
    }
}
