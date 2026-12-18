public class UpdateTenantGeolocationSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantGeolocationSettingsDto? UpdatedSettings { get; set; }

    public static UpdateTenantGeolocationSettingsResult Success(TenantGeolocationSettingsDto settings)
    {
        return new UpdateTenantGeolocationSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones de geolocalización actualizadas exitosamente",
            UpdatedSettings = settings
        };
    }

    public static UpdateTenantGeolocationSettingsResult Failure(string message)
    {
        return new UpdateTenantGeolocationSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}
