public class MarkAttendanceCommandValidator : AbstractValidator<MarkAttendanceCommand>
{
    public MarkAttendanceCommandValidator()
    {
        RuleFor(x => x.PersonId)
            .NotEmpty()
            .WithMessage("PersonId es requerido");

        RuleFor(x => x.AttendanceType)
            .IsInEnum()
            .WithMessage("Tipo de asistencia inválido");

        RuleFor(x => x.Timestamp)
            .NotEmpty()
            .WithMessage("Timestamp es requerido")
            .Must(BeReasonableTimestamp)
            .WithMessage("Timestamp debe estar dentro de un rango razonable");

        // ✅ CORREGIDO: GeoLat en lugar de Latitude
        RuleFor(x => x.GeoLat)
            .InclusiveBetween(-90, 90)
            .WithMessage("Latitud debe estar entre -90 y 90");

        // ✅ CORREGIDO: GeoLng en lugar de Longitude  
        RuleFor(x => x.GeoLng)
            .InclusiveBetween(-180, 180)
            .WithMessage("Longitud debe estar entre -180 y 180");

        RuleFor(x => x.GeoAccuracy)
            .GreaterThan(0)
            .WithMessage("Precisión GPS debe ser mayor a 0")
            .When(x => x.GeoAccuracy.HasValue);

        RuleFor(x => x.PhysicalDeviceId)
            .NotEmpty()
            .WithMessage("PhysicalDeviceId es requerido")
            .MaximumLength(100)
            .WithMessage("PhysicalDeviceId no puede exceder 100 caracteres");

        RuleFor(x => x.AuthenticationMethod)
            .IsInEnum()
            .WithMessage("Método de autenticación inválido");

        // ❌ REMOVIDO: BiometricConfidence ya no existe en SELF_SERVICE
    }

    private static bool BeReasonableTimestamp(DateTime timestamp)
    {
        var now = DateTime.UtcNow;
        var minTime = now.AddDays(-7); // Máximo 7 días atrás
        var maxTime = now.AddMinutes(5); // Máximo 5 minutos en el futuro
        
        return timestamp >= minTime && timestamp <= maxTime;
    }
}
