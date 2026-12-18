using CleanArchitecture.Domain.Common;
using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Domain.Entities;

/// <summary>
/// Unified entity representing all people in the system (admins, directors, leaders, workers).
/// Combines authentication credentials with business data in a single entity.
/// </summary>
public class Persona : BaseAuditableEntity
{
    // === IDENTIFICATION ===
    public Guid PersonaId { get; set; }
    public Guid? TenantId { get; set; }  // NULL only for SUPER_ADMIN
    public Guid? GroupId { get; set; }    // NULL for SUPER_ADMIN, ADMIN, DIRECTOR

    // === EXTERNAL IDENTIFIERS (for integrations) ===
    public string? ExternalId { get; set; }       // ID in external system (SCIM, HRIS)
    public string? EmployeeNumber { get; set; }   // Readable code "EMP-001" (payroll)

    // === PERSONAL DATA ===
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? DocumentNumber { get; set; }  // DNI/CUIT - Required except for SUPER_ADMIN
    public string Position { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }     // Primary phone

    // === ORGANIZATIONAL HIERARCHY ===
    public Guid? ManagerId { get; set; }         // FK to another Persona (direct manager)
    public string? Department { get; set; }      // May differ from Group
    public string? CostCenter { get; set; }      // For payroll/accounting

    // === EMPLOYMENT DATA ===
    public string EmploymentType { get; set; } = "FULL_TIME"; // FULL_TIME, PART_TIME, CONTRACTOR
    public Guid? EmployeeCategoryId { get; set; }  // FK to EmployeeCategory (Junior, Senior, etc.)
    public DateOnly? StartDate { get; set; }     // Employment start date
    public DateOnly? TerminationDate { get; set; } // Termination date

    // === LOCALIZATION ===
    public string Locale { get; set; } = "es-AR";              // For i18n
    public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";

    // === CREDENTIALS (optional) ===
    public bool HasCredentials { get; set; } = false;  // Checkbox "has login?"
    public string? Username { get; set; }        // UNIQUE if not NULL
    public string? Email { get; set; }           // UNIQUE if not NULL
    public string? PasswordHash { get; set; }
    public string? PasswordSalt { get; set; }

    // === ACCESS CONTROL ===
    public bool CanMarkOwnAttendance { get; set; } = false;  // "marks own attendance?"
    public bool HasMobileAccess { get; set; } = false;
    public DateTime? LastLoginAt { get; set; }

    // === DEVICE ===
    public string? DeviceAssignedId { get; set; }
    public bool ConfigurationSent { get; set; } = false;

    // === ENROLLMENT/BIOMETRICS ===
    public EnrollmentStatus EnrollmentStatus { get; set; } = EnrollmentStatus.Pending;
    public string? ProfilePhotoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? PhotoFileHash { get; set; }
    public string EnrollmentMethod { get; set; } = string.Empty;
    public DateTime? EnrolledAt { get; set; }
    public Guid? EnrolledBy { get; set; }  // PersonaId of who enrolled
    public string? PinCode { get; set; }

    // === FLAGS ===
    public bool IsActive { get; set; } = true;

    // === EXTENSIBILITY ===
    public string? Metadata { get; set; }  // JSON for custom tenant fields

    // === NAVIGATION PROPERTIES ===
    public virtual Tenant? Tenant { get; set; }
    public virtual Group? Group { get; set; }
    public virtual EmployeeCategory? EmployeeCategory { get; set; }
    public virtual Device? AssignedDevice { get; set; }
    public virtual Persona? Manager { get; set; }  // Direct manager
    public virtual Persona? EnrolledByPersona { get; set; }  // Who performed enrollment
    public virtual ICollection<Persona> DirectReports { get; set; } = new List<Persona>(); // Subordinates
    public virtual ICollection<PersonaRole> PersonaRoles { get; set; } = new List<PersonaRole>();
    public virtual ICollection<Attendance> Attendances { get; set; } = new List<Attendance>();

    // === BUSINESS METHODS ===

    /// <summary>
    /// Checks if the persona has a specific role.
    /// </summary>
    public bool HasRole(string roleKey)
    {
        return PersonaRoles?.Any(pr => pr.IsActive &&
                                       !pr.IsExpired() &&
                                       pr.Role?.RoleKey == roleKey) == true;
    }

    /// <summary>
    /// Checks if the persona has any of the specified roles.
    /// </summary>
    public bool HasAnyRole(params string[] roleKeys)
    {
        return PersonaRoles?.Any(pr => pr.IsActive &&
                                       !pr.IsExpired() &&
                                       roleKeys.Contains(pr.Role?.RoleKey)) == true;
    }

    /// <summary>
    /// Gets all active role keys for this persona.
    /// </summary>
    public IEnumerable<string> GetActiveRoleKeys()
    {
        return PersonaRoles?.Where(pr => pr.IsActive && !pr.IsExpired())
                           .Select(pr => pr.Role?.RoleKey)
                           .Where(rk => rk != null)
                           .Cast<string>() ?? Enumerable.Empty<string>();
    }

    /// <summary>
    /// Gets the primary (highest priority) role for this persona.
    /// </summary>
    public PersonaRole? GetPrimaryRole()
    {
        return PersonaRoles?.Where(pr => pr.IsActive && !pr.IsExpired())
                           .OrderBy(pr => pr.Priority)
                           .FirstOrDefault();
    }


    /// <summary>
    /// Gets the full name of the persona.
    /// </summary>
    public string FullName => $"{FirstName} {LastName}".Trim();

    /// <summary>
    /// Checks if the persona can log in (has credentials and is active).
    /// </summary>
    public bool CanLogin => HasCredentials && IsActive && !string.IsNullOrEmpty(Email) && !string.IsNullOrEmpty(PasswordHash);
}
