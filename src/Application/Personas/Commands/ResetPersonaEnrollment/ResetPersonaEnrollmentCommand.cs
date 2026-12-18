using MediatR;

namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaEnrollment;

public class ResetPersonaEnrollmentCommand : IRequest<ResetPersonaEnrollmentResult>
{
    public Guid PersonaId { get; set; }

    /// <summary>
    /// Si es true, también borra las fotos de perfil (ProfilePhotoUrl, ThumbnailUrl, PhotoFileHash)
    /// </summary>
    public bool ClearPhotos { get; set; } = false;
}
