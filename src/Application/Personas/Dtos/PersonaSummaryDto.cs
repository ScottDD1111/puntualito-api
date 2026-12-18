using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Personas.Dtos;

/// <summary>
/// Lightweight DTO for Persona, used in dropdowns and selections.
/// </summary>
public class PersonaSummaryDto
{
    public Guid PersonaId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? EmployeeNumber { get; set; }
    public string? ThumbnailUrl { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public bool IsActive { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public string? PrimaryRoleKey { get; set; }
}

/// <summary>
/// DTO for persona with attendance marking capabilities.
/// Used for lists where attendance can be marked.
/// </summary>
public class PersonaAttendanceDto
{
    public Guid PersonaId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? EmployeeNumber { get; set; }
    public string? ThumbnailUrl { get; set; }
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public bool CanMarkOwnAttendance { get; set; }

    // Current attendance state
    public string? CurrentState { get; set; } // "NOT_MARKED", "CHECKED_IN", "CHECKED_OUT"
    public TimeOnly? CheckInTime { get; set; }
    public TimeOnly? CheckOutTime { get; set; }
}
