using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Tandem.Api.Common;
using Tandem.Domain;

namespace Tandem.Api.Features.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record CurrentUserDto(Guid Id, string Email, string DisplayName, ThemePreference Theme);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record UpdatePreferencesRequest(ThemePreference Theme);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().EmailAddress();
        RuleFor(r => r.Password).NotEmpty();
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty();
        RuleFor(r => r.NewPassword).NotEmpty().MaximumLength(128)
            .NotEqual(r => r.CurrentPassword).WithMessage("The new password must differ from the current one.");
    }
}

public sealed class UpdatePreferencesRequestValidator : AbstractValidator<UpdatePreferencesRequest>
{
    public UpdatePreferencesRequestValidator()
    {
        RuleFor(r => r.Theme).IsInEnum();
    }
}

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/login", Login).AllowAnonymous().Validate<LoginRequest>();
        group.MapPost("/logout", Logout);
        group.MapGet("/me", Me);
        group.MapPost("/change-password", ChangePassword).Validate<ChangePasswordRequest>();
        group.MapPut("/preferences", UpdatePreferences).Validate<UpdatePreferencesRequest>();
    }

    private static async Task<IResult> Login(
        LoginRequest request, UserManager<User> userManager, SignInManager<User> signInManager)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null)
            return InvalidCredentials();

        var result = await signInManager.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return Results.Problem(statusCode: StatusCodes.Status423Locked, detail: "Too many failed attempts. Try again later.");
        if (!result.Succeeded)
            return InvalidCredentials();

        return Results.Ok(ToDto(user));
    }

    private static async Task<IResult> Logout(SignInManager<User> signInManager)
    {
        await signInManager.SignOutAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> Me(ClaimsPrincipal principal, UserManager<User> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId().ToString());
        return user is null ? Results.Unauthorized() : Results.Ok(ToDto(user));
    }

    private static async Task<IResult> ChangePassword(
        ChangePasswordRequest request, ClaimsPrincipal principal,
        UserManager<User> userManager, SignInManager<User> signInManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId().ToString());
        if (user is null)
            return Results.Unauthorized();

        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            // A wrong current password is a validation error, not a 401: the session itself is valid.
            return result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
                ? Problems.Invalid("currentPassword", "The current password is incorrect.")
                : Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["newPassword"] = result.Errors.Select(e => e.Description).ToArray(),
                });
        }

        // The security stamp changed; reissue the cookie so this session stays valid.
        await signInManager.RefreshSignInAsync(user);
        return Results.NoContent();
    }

    private static async Task<IResult> UpdatePreferences(
        UpdatePreferencesRequest request, ClaimsPrincipal principal, UserManager<User> userManager)
    {
        var user = await userManager.FindByIdAsync(principal.GetUserId().ToString());
        if (user is null)
            return Results.Unauthorized();

        user.Theme = request.Theme;
        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"Saving preferences failed: {string.Join("; ", result.Errors.Select(e => e.Description))}");

        return Results.Ok(ToDto(user));
    }

    private static IResult InvalidCredentials() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Invalid email or password.");

    private static CurrentUserDto ToDto(User user) => new(user.Id, user.Email!, user.DisplayName, user.Theme);
}
