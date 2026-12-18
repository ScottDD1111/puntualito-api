namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Acción a tomar con el líder anterior cuando se asigna un nuevo líder al grupo
/// </summary>
public enum OldLeaderAction
{
    /// <summary>
    /// No hay líder anterior o no se requiere acción
    /// </summary>
    None = 0,

    /// <summary>
    /// Crear una Persona para el líder anterior y convertirlo a WORKER
    /// (para que pueda marcar su asistencia)
    /// </summary>
    CreatePersonAndConvertToWorker = 1,

    /// <summary>
    /// Convertir a WORKER (cuando ya tiene Persona vinculada)
    /// </summary>
    ConvertToWorker = 2,

    /// <summary>
    /// Desactivar el usuario del líder anterior
    /// </summary>
    Deactivate = 3
}
