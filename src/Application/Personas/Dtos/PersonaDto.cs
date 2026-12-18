using CleanArchitecture.Domain.Enums;

namespace CleanArchitecture.Application.Personas.Dtos;

/// <summary>
/// Main DTO for Persona, used in listings and general operations.
/// </summary>
public class PersonaDto
{
    public Guid PersonaId { get; set; }
    public Guid? TenantId { get; set; }
    public Guid? GroupId { get; set; }
    public string? GroupName { get; set; }

    // Personal Info
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? DocumentNumber { get; set; }
    public string? EmployeeNumber { get; set; }
    public string Position { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }

    // Organizational
    public string? Department { get; set; }
    public Guid? ManagerId { get; set; }
    public string? ManagerName { get; set; }

    // Employee Category
    public Guid? EmployeeCategoryId { get; set; }
    public string? EmployeeCategoryName { get; set; }
    public string? EmployeeCategoryCode { get; set; }

    // Credentials
    public bool HasCredentials { get; set; }
    public string? Username { get; set; }
    public bool CanMarkOwnAttendance { get; set; }
    public bool HasMobileAccess { get; set; }
    public DateTime? LastLoginAt { get; set; }

    // Roles
    public string PrimaryRoleKey { get; set; } = string.Empty;
    public string PrimaryRoleName { get; set; } = string.Empty;
    public List<string> ActiveRoles { get; set; } = new();

    // Enrollment
    public EnrollmentStatus EnrollmentStatus { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public DateTime? EnrolledAt { get; set; }
    public string? EnrollmentMethod { get; set; }

    // Status
    public bool IsActive { get; set; }
    public DateTimeOffset Created { get; set; }
    public DateTimeOffset? LastModified { get; set; }

    // Group mode (for workers)
    public string? GroupModeKey { get; set; }
    public string? GroupModeName { get; set; }
}
