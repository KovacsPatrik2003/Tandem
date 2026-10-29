using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Tandem.Api.Common;
using Tandem.Domain;

namespace Tandem.Api.Features.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record CurrentUserDto(Guid Id, string Email, string DisplayName);

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().EmailAddress();
        RuleFor(r => r.Password).NotEmpty();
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

    private static IResult InvalidCredentials() =>
        Results.Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Invalid email or password.");

    private static CurrentUserDto ToDto(User user) => new(user.Id, user.Email!, user.DisplayName);
}
