namespace CleanArchitecture.Application.Features.Roles.Commands.CreateCustomRole;

public class CreateCustomRoleResult
{
    public bool Succeeded { get; set; }
    public int RoleId { get; set; }
    public string RoleKey { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public List<string> Warnings { get; set; } = new();
    
    public static CreateCustomRoleResult Success(int roleId, string roleKey, List<string>? warnings = null)
    {
        return new CreateCustomRoleResult
        {
            Succeeded = true,
            RoleId = roleId,
            RoleKey = roleKey,
            Warnings = warnings ?? new()
        };
    }
    
    public static CreateCustomRoleResult Failure(string errorMessage)
    {
        return new CreateCustomRoleResult
        {
            Succeeded = false,
            ErrorMessage = errorMessage
        };
    }
}
