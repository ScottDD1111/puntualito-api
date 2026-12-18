using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.CreatePersona;

public class CreatePersonaCommand : IRequest<CreatePersonaResult>
{
    // === REQUIRED FIELDS ===
    public required string FirstName { get; set; }
    public required string LastName { get; set; }

    // === OPTIONAL IDENTIFICATION ===
    public string? DocumentNumber { get; set; }
    public string? EmployeeNumber { get; set; }
    public string? ExternalId { get; set; }

    // === ORGANIZATIONAL ===
    public Guid? GroupId { get; set; }          // Required for workers
    public Guid? ManagerId { get; set; }
    public string Position { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? CostCenter { get; set; }

    // === CONTACT ===
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }          // Required if HasCredentials

    // === EMPLOYMENT ===
    public string EmploymentType { get; set; } = "FULL_TIME";
    public DateOnly? StartDate { get; set; }

    // === LOCALIZATION ===
    public string Locale { get; set; } = "es-AR";
    public string Timezone { get; set; } = "America/Argentina/Buenos_Aires";

    // === CREDENTIALS ===
    public bool HasCredentials { get; set; }    // Does this person need login access?
    public string? Username { get; set; }
    public string? Password { get; set; }       // Required if HasCredentials

    // === ACCESS CONTROL ===
    public bool CanMarkOwnAttendance { get; set; }
    public bool HasMobileAccess { get; set; }

    // === ROLES ===
    public List<int> RoleIds { get; set; } = new();  // Role IDs to assign

    // === PHOTO ===
    public string? PhotoData { get; set; }      // Base64 photo data

    // === EXTENSIBILITY ===
    public string? Metadata { get; set; }
}
