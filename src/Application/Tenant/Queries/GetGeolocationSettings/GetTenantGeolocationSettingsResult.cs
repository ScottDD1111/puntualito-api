public class GetTenantGeolocationSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantGeolocationSettingsDto? Settings { get; set; }

    public static GetTenantGeolocationSettingsResult Success(TenantGeolocationSettingsDto settings)
    {
        return new GetTenantGeolocationSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones obtenidas exitosamente",
            Settings = settings
        };
    }

    public static GetTenantGeolocationSettingsResult Failure(string message)
    {
        return new GetTenantGeolocationSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}
