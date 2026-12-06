using System.ComponentModel.DataAnnotations;
using System.Text;

namespace OrderFlow.Api.Infrastructure.Auth;

/// <summary>JWT settings, bound from the "Jwt" configuration section.</summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>HMAC-SHA256 key. Must be at least 32 bytes; supply via secrets or environment, never commit it.</summary>
    [Required]
    public string SigningKey { get; set; } = string.Empty;

    [Range(1, 24 * 60)]
    public int AccessTokenMinutes { get; set; } = 60;

    public bool HasStrongSigningKey => Encoding.UTF8.GetByteCount(SigningKey) >= 32;
}

/// <summary>Rate limit for the /api/auth endpoints, bound from the "Auth" configuration section.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Requests per client IP per window.</summary>
    [Range(1, 100_000)]
    public int RateLimitPermitLimit { get; set; } = 10;

    [Range(1, 3600)]
    public int RateLimitWindowSeconds { get; set; } = 60;
}

/// <summary>Optional first administrator, created at startup if it does not exist yet.</summary>
public sealed class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";

    public string? Email { get; set; }

    public string? Password { get; set; }

    public string FullName { get; set; } = "Shop Administrator";
}
