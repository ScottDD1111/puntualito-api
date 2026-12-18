public class GetTenantBiometricSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantBiometricSettingsDto? Settings { get; set; }

    public static GetTenantBiometricSettingsResult Success(TenantBiometricSettingsDto settings)
    {
        return new GetTenantBiometricSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones obtenidas exitosamente",
            Settings = settings
        };
    }

    public static GetTenantBiometricSettingsResult Failure(string message)
    {
        return new GetTenantBiometricSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}
