public class UpdateTenantBiometricSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantBiometricSettingsDto? UpdatedSettings { get; set; }

    public static UpdateTenantBiometricSettingsResult Success(TenantBiometricSettingsDto settings)
    {
        return new UpdateTenantBiometricSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones biométricas actualizadas exitosamente",
            UpdatedSettings = settings
        };
    }

    public static UpdateTenantBiometricSettingsResult Failure(string message)
    {
        return new UpdateTenantBiometricSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}
