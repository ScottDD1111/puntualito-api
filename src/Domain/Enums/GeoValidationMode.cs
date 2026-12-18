namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Modo de validación geográfica para asistencias
/// </summary>
public enum GeoValidationMode
{
    /// <summary>
    /// Desactivada - No valida ubicación
    /// </summary>
    Disabled = 0,

    /// <summary>
    /// Permisiva - La marca se registra normal y queda señalada como fuera del area
    /// (IsGeoValid = false). El dueño la mira cuando quiere.
    /// </summary>
    Permissive = 1,

    /// <summary>
    /// Estricta - La marca TAMBIEN se registra, pero queda PendingApproval: no cuenta hasta
    /// que un Director o Admin la apruebe a mano.
    ///
    /// OJO: el nombre y el comentario anterior decian "NO permite registrar", y es falso.
    /// Ni este modo ni ningun otro rechazan una marca: el servidor nunca bloquea por
    /// ubicacion (ver AttendanceValidationService y MarkAttendanceCommandHandler). Lo unico
    /// que decide el modo es si la marca entra lista o entra esperando aprobacion.
    /// </summary>
    Strict = 2
}
