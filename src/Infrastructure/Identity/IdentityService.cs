using System.Security.Authentication;
using CleanArchitecture.Application.Common.Interfaces;
using CleanArchitecture.Application.Common.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CleanArchitecture.Infrastructure.Identity;

public class IdentityService(
    UserManager<ApplicationUser> userManager,
    IUserClaimsPrincipalFactory<ApplicationUser> userClaimsPrincipalFactory,
    IAuthorizationService authorizationService,
    IAppLogger logger)
    : IIdentityService
{
    public async Task<string> GetUserNameAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user == null)
        {
            throw new NotFoundException(userId, nameof(user));
        }

        return user.UserName!;
    }

    public async Task<UserDto> GetUserByEmail(string email)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            throw new NotFoundException(email, nameof(user));
        }

        return new UserDto() { Id = user.Id, UserName = user.UserName, Email = user.Email };
    }

    public async Task<UserDto> CreateUserAsync(string userName, string password)
    {
        var user = new ApplicationUser() { UserName = userName, Email = userName, };

        var result = await userManager.CreateAsync(user, password);

        if (!result.Succeeded)
        {
            throw new AuthenticationException("Failed to create user");
        }

        return new UserDto() { Id = user.Id, UserName = user.UserName, Email = user.Email };
    }

    public async Task<UserDto> ConfirmEmailAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new AuthenticationException("User not found");
        }

        user.EmailConfirmed = true;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new AuthenticationException("Failed to confirm email");
        }

        return new UserDto() { Id = user.Id, UserName = user.UserName, Email = user.Email };
    }

    public async Task<UserDto> GetUserByIdAsync(string userId)
    {
        var user = await userManager.Users.FirstOrDefaultAsync(user => user.Id == userId);
        if (user == null)
        {
            throw new NotFoundException(userId, nameof(user));
        }

        return new UserDto() { Id = user.Id, UserName = user.UserName, Email = user.Email };
    }

    public async Task<bool> IsInRoleAsync(string userId, string role)
    {
        var user = await userManager.FindByIdAsync(userId);

        return user != null && await userManager.IsInRoleAsync(user, role);
    }

    public async Task<bool> AuthorizeAsync(string userId, string policyName)
    {
        var user = await userManager.FindByIdAsync(userId);

        if (user == null)
        {
            return false;
        }

        var principal = await userClaimsPrincipalFactory.CreateAsync(user);

        var result = await authorizationService.AuthorizeAsync(principal, policyName);

        return result.Succeeded;
    }

    public async Task<Result> DeleteUserAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);

        return user != null ? await DeleteUserAsync(user) : Result.Success();
    }

    public IQueryable<UserDto> GetUsersAsQueryable()
    {
        return userManager.Users.Select(user => new UserDto { Id = user.Id, UserName = user.UserName, Email = user.Email });
    }

    public async Task<string> GetPassword(string email)
    {
        var user = await userManager.Users.Where(user => user.Email == email).Select(user => new { password = user.PasswordHash, })
            .FirstOrDefaultAsync();

        if (user == null) throw new AuthenticationException("User not found");

        return user.password!;
    }
    
    public async Task<string> GeneratePasswordResetTokenAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new AuthenticationException("User not found");
        }

        return await userManager.GeneratePasswordResetTokenAsync(user);
    }

    public async Task ResetPasswordAsync(string email, string token, string password)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            throw new AuthenticationException("User not found");
        }

        var result = await userManager.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            logger.LogError(new InvalidOperationException(errors), "Failed to reset password for user {Email}: {Errors}", typeof(IdentityService), email, errors); throw new AuthenticationException($"Failed to reset password: {errors}");
        }
    }

    public async Task<Result> DeleteUserAsync(ApplicationUser user)
    {
        var result = await userManager.DeleteAsync(user);

        return result.ToApplicationResult();
    }
}
