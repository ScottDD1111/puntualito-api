using CleanArchitecture.Application.Common.Models;

namespace CleanArchitecture.Application.Groups.Dtos;

public class PersonProfileDto
{
    public Guid PersonId { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public bool IsActive { get; set; }

    // Enrollment fields for Flutter sync
    public bool IsEnrolled { get; set; }
    public string? ProfilePhotoUrl { get; set; }
    public string? ThumbnailUrl { get; set; }
    public DateTime? EnrolledAt { get; set; }
    public string EnrollmentMethod { get; set; } = string.Empty;
    public string? PhotoFileHash { get; set; }

    // Full name helper for UI
    public string FullName => $"{FirstName} {LastName}".Trim();
}
