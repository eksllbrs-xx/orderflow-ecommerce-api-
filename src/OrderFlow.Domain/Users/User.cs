namespace OrderFlow.Domain.Users;

public enum UserRole
{
    Customer = 0,
    Admin = 1,
}

/// <summary>A person who can sign in: a customer, or shop staff (admin).</summary>
public sealed class User
{
    public const int EmailMaxLength = 254;
    public const int FullNameMaxLength = 100;

    // Required by EF Core.
    private User()
    {
    }

    public User(string email, string fullName, UserRole role, DateTime createdUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);

        Id = Guid.CreateVersion7(createdUtc);
        Email = NormalizeEmail(email);
        FullName = fullName.Trim();
        Role = role;
        CreatedUtc = createdUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>Stored lower-case and trimmed so lookups are case-insensitive.</summary>
    public string Email { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string PasswordHash { get; private set; } = string.Empty;

    public UserRole Role { get; private set; }

    public DateTime CreatedUtc { get; private set; }

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public void SetPasswordHash(string passwordHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        PasswordHash = passwordHash;
    }
}
