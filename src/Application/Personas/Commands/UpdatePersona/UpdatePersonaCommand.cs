using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.UpdatePersona;

public class UpdatePersonaCommand : IRequest<UpdatePersonaResult>
{
    public Guid PersonaId { get; set; }

    // === PERSONAL DATA ===
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? DocumentNumber { get; set; }
    public string? EmployeeNumber { get; set; }
    public string? ExternalId { get; set; }
    public string? Position { get; set; }
    public string? PhoneNumber { get; set; }

    // === ORGANIZATIONAL ===
    public Guid? GroupId { get; set; }
    public Guid? ManagerId { get; set; }
    public string? Department { get; set; }
    public string? CostCenter { get; set; }

    // === EMPLOYMENT ===
    public string? EmploymentType { get; set; }
    public DateOnly? StartDate { get; set; }
    public DateOnly? TerminationDate { get; set; }

    // === LOCALIZATION ===
    public string? Locale { get; set; }
    public string? Timezone { get; set; }

    // === CREDENTIALS ===
    public bool? HasCredentials { get; set; }
    public string? Email { get; set; }
    public string? Username { get; set; }
    public string? NewPassword { get; set; }

    // === ACCESS CONTROL ===
    public bool? CanMarkOwnAttendance { get; set; }
    public bool? HasMobileAccess { get; set; }

    // === STATUS ===
    public bool? IsActive { get; set; }

    // === ROLES ===
    public List<int>? RoleIds { get; set; }

    // === EXTENSIBILITY ===
    public string? Metadata { get; set; }
}
