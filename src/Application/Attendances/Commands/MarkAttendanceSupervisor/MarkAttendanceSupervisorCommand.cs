using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Attendances.Commands.MarkAttendanceSupervisor;

public record MarkAttendanceSupervisorCommand : IRequest<AttendanceResult>
{
    // Datos básicos del marcaje
    public Guid PersonId { get; init; }
    public Guid MarkedByPersonaId { get; init; } // Supervisor que marca
    public AttendanceType AttendanceType { get; init; }
    public DateTime Timestamp { get; init; }
    public Guid TenantId { get; init; }
    
    // Geolocalización
    public decimal Latitude { get; init; }
    public decimal Longitude { get; init; }
    public decimal? GeoAccuracy { get; init; }
    
    // Validaciones realizadas por el dispositivo/supervisor
    public bool DeviceGeoValid { get; init; }
    public bool DeviceBiometricValid { get; init; }
    public decimal? BiometricConfidence { get; init; }
    public AuthenticationMethod AuthenticationMethod { get; init; }
    public bool DeviceScheduleValid { get; init; } = true;
    public bool DeviceStateTransitionValid { get; init; } = true;
    
    // Información del dispositivo
    public required string PhysicalDeviceId { get; init; }
    public bool IsOfflineSync { get; init; } = false;
    public string? LocalAttendanceId { get; init; }
    
    // Campos específicos de supervisor
    public string? SupervisorNotes { get; init; }
    public bool RequireApproval { get; init; } = false;
    public string? PhotoEvidence { get; init; } // Base64 de foto de evidencia
}
