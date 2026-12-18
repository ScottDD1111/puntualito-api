using CleanArchitecture.Application.GroupLocations.Dtos;

public class GroupDetailsDto
{
    public Guid GroupId { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid GroupTypeDefinitionId { get; set; }
    public string? GroupTypeName { get; set; }
    public Guid? ParentGroupId { get; set; }
    public string? ParentGroupName { get; set; }

    // Director (requerido)
    public Guid DirectorPersonaId { get; set; }
    public string DirectorFullName { get; set; } = string.Empty;
    public string DirectorEmail { get; set; } = string.Empty;

    public Guid? LeaderPersonaId { get; set; }
    public string? LeaderFullName { get; set; }
    public string? LeaderEmail { get; set; }

    public string? ModeKey { get; set; }
    public string? ModeName { get; set; }

    public bool IsActive { get; set; }

    public int PersonCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<GroupPersonDto> Persons { get; set; } = new();
    public List<object> RecentAttendances { get; set; } = new();

    // Ubicaciones del grupo
    public List<GroupLocationDto> Locations { get; set; } = new();
}

public class GroupPersonDto
{
    public Guid PersonId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string DocumentNumber { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool HasBiometricData { get; set; }
}
