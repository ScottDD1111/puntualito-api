namespace CleanArchitecture.Application.Personas.Commands.ResetPersonaDevice;

public class ResetPersonaDeviceResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? PreviousDeviceId { get; set; }

    public static ResetPersonaDeviceResult Success(string? previousDeviceId = null) => new()
    {
        IsSuccess = true,
        // Antes decia "la persona puede loguearse desde un nuevo dispositivo", y era falso: el
        // login con PIN exige DeviceAssignedId == el telefono que llama (LoginWithPinCommand:80)
        // y este reset pone ese campo en NULL. Despues del reset NINGUN dispositivo coincide, y
        // la persona no entra hasta reactivarse. Verificado end-to-end el 2026-10-09.
        Message = "Dispositivo liberado. Para volver a fichar, la persona necesita un código de "
            + "activación nuevo y activarse otra vez desde su teléfono.",
        PreviousDeviceId = previousDeviceId
    };

    public static ResetPersonaDeviceResult Failure(string message) => new()
    {
        IsSuccess = false,
        Message = message
    };
}
