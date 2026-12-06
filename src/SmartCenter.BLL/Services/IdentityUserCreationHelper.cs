using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using SmartCenter.BLL.Common;
using SmartCenter.DAL.Entities;
using SmartCenter.DAL.Enums;

namespace SmartCenter.BLL.Services;

internal static class IdentityUserCreationHelper
{
    private static readonly EmailAddressAttribute EmailValidator = new();

    public static async Task<ServiceResult<ApplicationUser>> CreateUserWithRoleAsync(
        UserManager<ApplicationUser> userManager,
        string fullName,
        string email,
        string? phone,
        string? password,
        RoleName role)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return ServiceResult<ApplicationUser>.Validation("Full name is required.");

        var normalizedEmail = email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !EmailValidator.IsValid(normalizedEmail))
            return ServiceResult<ApplicationUser>.Validation("A valid email address is required.");

        if (await userManager.FindByEmailAsync(normalizedEmail) != null)
            return ServiceResult<ApplicationUser>.Validation($"Email '{normalizedEmail}' is already registered.");

        var effectivePassword = string.IsNullOrWhiteSpace(password)
            ? $"Sc!{Guid.NewGuid():N}"[..16]
            : password;

        var user = new ApplicationUser
        {
            UserName = normalizedEmail,
            Email = normalizedEmail,
            EmailConfirmed = true,
            FullName = fullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            IsActive = true,
            CenterId = 1
        };

        var createResult = await userManager.CreateAsync(user, effectivePassword);
        if (!createResult.Succeeded)
        {
            return ServiceResult<ApplicationUser>.Validation(
                string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, role.ToString());
        if (!roleResult.Succeeded)
        {
            return ServiceResult<ApplicationUser>.Validation(
                string.Join("; ", roleResult.Errors.Select(e => e.Description)));
        }

        return ServiceResult<ApplicationUser>.Success(user);
    }
}
