using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Personas.Dtos;

/// <summary>
/// Detailed DTO for Persona with all information including roles and assigned groups.
/// </summary>
public class PersonaDetailsDto
{
    public Guid PersonaId { get; set; }
    public Guid? TenantId { get; set; }
    public string? TenantName { get; set; }

    // === IDENTIFICATION ===
    public string? ExternalId { get; set; }
    public string? EmployeeNumber { get; set; }

    // === PERSONAL DATA ===
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? DocumentNumber { get; set; }
    public string Position { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }

    // === ORGANIZATIONAL HIERARCHY ===
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }
    public Guid? ManagerId { get; set; }
    public string? ManagerName { get; set; }
    public string? Department { get; set; }
    public string? CostCenter { get; set; }

    // === EMPLOYMENT DATA ===
    public string EmploymentType { get; set; } = "FULL_TIME";
    public DateOnly? StartDate { get; set; }
    public DateOnly? TerminationDate { get; set; }

    // === LOCALIZATION ===
    public string Locale { get; set; } = "es-AR";
    public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";

    // === CREDENTIALS ===
    public bool HasCredentials { get; set; }
    public string? Username { get; set; }

    // === ACCESS CONTROL ===
    public bool CanMarkOwnAttendance { get; set; }
    public bool HasMobileAccess { get; set; }
    public DateTime? LastLoginAt { get; set; }

    // === DEVICE ===
    public string? DeviceAssignedId { get; set; }
    public bool ConfigurationSent { get; set; }

    // === ENROLLMENT/BIOMETRICS ===
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? EnrollmentMethod { get; set; }
    public DateTime? EnrolledAt { get; set; }
    public Guid? EnrolledBy { get; set; }
    public string? EnrolledByName { get; set; }
    public bool HasPinCode { get; set; }

    // === STATUS ===
    public bool IsActive { get; set; }

    // === EXTENSIBILITY ===
    public string? Metadata { get; set; }

    // === ROLES ===
    public List<PersonaRoleDto> Roles { get; set; } = new();
    public List<PersonaRoleDto> ActiveRoles { get; set; } = new();
    public string PrimaryRoleKey { get; set; } = string.Empty;
    public string PrimaryRoleName { get; set; } = string.Empty;

    // === ASSIGNED GROUPS (for Directors/Leaders) ===
    public List<AssignedGroupDto> AssignedGroups { get; set; } = new();

    // === GROUP MODE ===
    public string? GroupModeKey { get; set; }
    public string? GroupModeName { get; set; }

    // === DIRECT REPORTS ===
    public int DirectReportsCount { get; set; }

    // === AUDIT ===
    public DateTimeOffset Created { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset? LastModified { get; set; }
    public string? LastModifiedBy { get; set; }
}

/// <summary>
/// DTO for role assignment information.
/// </summary>
public class PersonaRoleDto
{
    public Guid PersonaRoleId { get; set; }
    public int RoleId { get; set; }
    public string RoleKey { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int Priority { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public string AssignedBy { get; set; } = string.Empty;
    public bool IsExpired { get; set; }
}

/// <summary>
/// DTO for groups assigned to a persona (as Director or Leader).
/// </summary>
public class AssignedGroupDto
{
    public Guid GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
    public string? ModeKey { get; set; }
    public string? ModeName { get; set; }
    public string AssignmentType { get; set; } = string.Empty; // "DIRECTOR" or "LEADER"
    public int MemberCount { get; set; }
    public bool IsActive { get; set; }
}
