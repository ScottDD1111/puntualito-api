using CleanArchitecture.Application.Common.Models;

namespace CleanArchitecture.Application.Common.Interfaces;

public interface IIdentityService
{
    Task<string> GetUserNameAsync(string userId);
    
    Task<UserDto> GetUserByEmail(string email);

    Task<bool> IsInRoleAsync(string userId, string role);

    Task<bool> AuthorizeAsync(string userId, string policyName);

    Task<UserDto> CreateUserAsync(string userName, string password);

    Task<UserDto> ConfirmEmailAsync(string userId);

    Task<UserDto> GetUserByIdAsync(string userId);

    Task<Result> DeleteUserAsync(string userId);

    IQueryable<UserDto> GetUsersAsQueryable();

    Task<string> GetPassword(string email);
    
    Task<string> GeneratePasswordResetTokenAsync(string userId);
    
    Task ResetPasswordAsync(string email, string token, string password);
}
