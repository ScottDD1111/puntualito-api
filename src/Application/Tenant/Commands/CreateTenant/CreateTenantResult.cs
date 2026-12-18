namespace CleanArchitecture.Application.Tenants.Commands.CreateTenant;

public class CreateTenantResult
{
    public bool IsSuccess { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid TenantId { get; set; }
    public string TenantCode { get; set; } = string.Empty;
    public Guid AdminUserId { get; set; }
    public List<string> ValidationErrors { get; set; } = new();
    public TenantSetupDto? TenantSetup { get; set; }

    public static CreateTenantResult Success(Guid tenantId, string tenantCode, Guid adminUserId, TenantSetupDto setup)
    {
        return new CreateTenantResult
        {
            IsSuccess = true,
            Message = "Tenant creado exitosamente",
            TenantId = tenantId,
            TenantCode = tenantCode,
            AdminUserId = adminUserId,
            TenantSetup = setup
        };
    }

    public static CreateTenantResult Failure(string message)
    {
        return new CreateTenantResult
        {
            IsSuccess = false,
            Message = message
        };
    }

    public static CreateTenantResult ValidationFailure(List<string> errors)
    {
        return new CreateTenantResult
        {
            IsSuccess = false,
            Message = "Errores de validación",
            ValidationErrors = errors
        };
    }
}
