using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Api.Data;
using OrderFlow.Api.Infrastructure;
using OrderFlow.Api.Infrastructure.Auth;
using OrderFlow.Domain.Users;

namespace OrderFlow.Api.Features.Auth;

/// <summary>Passwords: 10–128 characters, no forced character classes (NIST SP 800-63B).</summary>
public sealed record RegisterRequest(
    [property: Required, EmailAddress, StringLength(User.EmailMaxLength)] string Email,
    [property: Required, StringLength(128, MinimumLength = 10)] string Password,
    [property: Required, StringLength(User.FullNameMaxLength, MinimumLength = 2)] string FullName);

public sealed record LoginRequest(
    [property: Required, EmailAddress] string Email,
    [property: Required] string Password);

public sealed record AuthResponse(string AccessToken, DateTime ExpiresUtc, string TokenType = "Bearer");

public sealed record UserResponse(Guid Id, string Email, string FullName, string Role, DateTime CreatedUtc)
{
    public static UserResponse From(User user) => new(user.Id, user.Email, user.FullName, user.Role.ToString(), user.CreatedUtc);
}

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth")
            .RequireRateLimiting(AuthServiceCollectionExtensions.AuthRateLimitPolicy);

        group.MapPost("/register", Register).WithSummary("Create a customer account");
        group.MapPost("/login", Login).WithSummary("Sign in and receive an access token");
        group.MapGet("/me", Me).RequireAuthorization().WithSummary("The signed-in user");
        return app;
    }

    private static async Task<Results<Created<UserResponse>, ProblemHttpResult>> Register(
        RegisterRequest request, OrderFlowDbContext db, IPasswordHasher<User> hasher, TimeProvider time, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return EmailTaken();
        }

        var user = new User(email, request.FullName, UserRole.Customer, time.GetUtcNow().UtcDateTime);
        user.SetPasswordHash(hasher.HashPassword(user, request.Password));
        db.Users.Add(user);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            return EmailTaken(); // two sign-ups with the same email at the same moment: the unique index wins
        }

        return TypedResults.Created("/api/auth/me", UserResponse.From(user));

        static ProblemHttpResult EmailTaken() => TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict, title: "Email already registered", detail: "An account with this email already exists.");
    }

    private static async Task<Results<Ok<AuthResponse>, ProblemHttpResult>> Login(
        LoginRequest request, OrderFlowDbContext db, IPasswordHasher<User> hasher, TokenService tokens, CancellationToken ct)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, ct);
        var result = user is null ? PasswordVerificationResult.Failed : hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);

        if (user is null || result == PasswordVerificationResult.Failed)
        {
            // Same answer for an unknown email and a wrong password: no account discovery.
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Sign-in failed", detail: "Invalid email or password.");
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.SetPasswordHash(hasher.HashPassword(user, request.Password));
            await db.SaveChangesAsync(ct);
        }

        var token = tokens.CreateAccessToken(user);
        return TypedResults.Ok(new AuthResponse(token.Value, token.ExpiresUtc));
    }

    private static async Task<Results<Ok<UserResponse>, NotFound>> Me(ClaimsPrincipal principal, OrderFlowDbContext db, CancellationToken ct)
    {
        var userId = principal.GetUserId();
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);
        return user is null ? TypedResults.NotFound() : TypedResults.Ok(UserResponse.From(user));
    }
}
