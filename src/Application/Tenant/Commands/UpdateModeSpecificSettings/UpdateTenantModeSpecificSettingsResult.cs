public class UpdateTenantModeSpecificSettingsResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public TenantModeSettingDto? UpdatedSetting { get; set; }

    public static UpdateTenantModeSpecificSettingsResult Success(TenantModeSettingDto setting)
    {
        return new UpdateTenantModeSpecificSettingsResult
        {
            IsSuccess = true,
            Message = "Configuraciones de modo actualizadas exitosamente",
            UpdatedSetting = setting
        };
    }

    public static UpdateTenantModeSpecificSettingsResult Failure(string message)
    {
        return new UpdateTenantModeSpecificSettingsResult
        {
            IsSuccess = false,
            Message = message
        };
    }
}
