namespace CleanArchitecture.Application.Features.Groups.Queries.GetGroupPersons;

public class GroupPersonDto
{
    public Guid PersonId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? DocumentNumber { get; set; }
    public bool IsActive { get; set; }
    public bool HasBiometricData { get; set; }
    public DateTime CreatedAt { get; set; }

    // ⭐ NUEVO: Información del modo del grupo
    public string? GroupMode { get; set; }
    public string? GroupModeName { get; set; }

    // ⭐ NUEVO: Estado de la persona según el modo
    public bool HasPhoto { get; set; }
    public string EnrollmentStatus { get; set; } = string.Empty;
    public string? EnrollmentMethod { get; set; }
    public bool ReadyForAttendance { get; set; }
    public string StatusMessage { get; set; } = string.Empty;
}
