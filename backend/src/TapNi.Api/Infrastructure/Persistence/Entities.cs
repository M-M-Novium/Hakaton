namespace TapNi.Api.Infrastructure.Persistence;

// Entiteti iz TAPNI_SPEC.md 5.2. Početna migracija uvodi sve, iako ih skelet ne koristi sve
// (design.md, odluka 3); izmene oblika idu novom migracijom. Na serveru NE postoje profili građana.

public sealed class Institution
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Kratka oznaka ustanove (npr. <c>fpn</c>); deo ključeva <c>custom.&lt;ustanova&gt;.&lt;polje&gt;</c>.</summary>
    public required string Slug { get; set; }

    public required string Name { get; set; }

    public List<Desk> Desks { get; set; } = [];
}

public sealed class Desk
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    /// <summary>SHA-256 heš ključa šaltera; sam ključ se nigde ne čuva.</summary>
    public required byte[] DeskKeyHash { get; set; }
}

public enum StaffRole
{
    Clerk,
    Admin,
}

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

    /// <summary>Šalter službenika; admin nema šalter.</summary>
    public Guid? DeskId { get; set; }

    public Desk? Desk { get; set; }

    public static string NormalizeUsername(string username) => username.Trim().ToLowerInvariant();
}

public sealed class FormTemplate
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string Name { get; set; }

    public string Type { get; set; } = "pdf";

    public required byte[] OriginalFile { get; set; }

    /// <summary>Rezultat analize u obliku contracts/schemas/analysis-result.schema.json (jsonb).</summary>
    public string? AnalysisResult { get; set; }

    public string? AnalyzerVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class FormPackage
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid InstitutionId { get; set; }

    public Institution Institution { get; set; } = null!;

    public required string ServiceName { get; set; }

    /// <summary>Lista <c>profile_key</c> vrednosti koje su obavezne za paket (jsonb niz).</summary>
    public string RequiredFields { get; set; } = "[]";

    public List<FormPackageTemplate> Templates { get; set; } = [];
}

public sealed class FormPackageTemplate
{
    public Guid PackageId { get; set; }

    public FormPackage Package { get; set; } = null!;

    public Guid TemplateId { get; set; }

    public FormTemplate Template { get; set; } = null!;

    public int Position { get; set; }
}

public enum SessionStatus
{
    Waiting,
    Received,
    Printed,
    Expired,
}

public sealed class Session
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid DeskId { get; set; }

    public Desk Desk { get; set; } = null!;

    public Guid PackageId { get; set; }

    public FormPackage Package { get; set; } = null!;

    public SessionStatus Status { get; set; } = SessionStatus.Waiting;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public byte[]? PublicKey { get; set; }

    /// <summary>Privatni ključ sesije (PKCS#8); briše se posle prijema podneska i pri isteku.</summary>
    public byte[]? PrivateKey { get; set; }

    /// <summary>Heš jednokratnog tokena iz QR koda.</summary>
    public byte[]? TokenHash { get; set; }
}

public sealed class Submission
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid SessionId { get; set; }

    public Session Session { get; set; } = null!;

    /// <summary>Potvrđene vrednosti polja (jsonb); briše se posle štampe, najkasnije posle 24h.</summary>
    public required string Data { get; set; }

    public byte[]? FilledDocument { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }

    public DateTimeOffset DeleteAfter { get; set; }
}
