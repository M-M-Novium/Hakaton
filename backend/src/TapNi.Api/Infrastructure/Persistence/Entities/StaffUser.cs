namespace TapNi.Api.Infrastructure.Persistence;

public sealed class StaffUser
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Username { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>Heš lozinke (ASP.NET Core Identity <c>PasswordHasher</c>, PBKDF2).</summary>
    public string PasswordHash { get; set; } = string.Empty;

    public StaffRole Role { get; set; }

    /// <summary>
    /// Šalter radnika; svaki radnik ga ima (ograničenje <c>ck_users_clerk_has_desk</c>). Kolona ostaje nullable do
    /// druge migracije (4.12).
    /// </summary>
    public Guid? DeskId { get; set; }

    public Desk? Desk { get; set; }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();
}
