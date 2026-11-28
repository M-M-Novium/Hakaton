using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Enum u bazi kao tekst malim slovima (npr. <c>clerk</c>, <c>waiting</c>), kao u TAPNI_SPEC.md 5.2.</summary>
internal static class EnumValues
{
    public static ValueConverter<TEnum, string> Converter<TEnum>()
        where TEnum : struct, Enum => new(value => ToValue(value), value => Parse<TEnum>(value));

    public static string ToValue<TEnum>(TEnum value)
        where TEnum : struct, Enum => value.ToString().ToLowerInvariant();

    public static TEnum Parse<TEnum>(string value)
        where TEnum : struct, Enum => Enum.Parse<TEnum>(value, ignoreCase: true);
}

internal sealed class InstitutionConfiguration : IEntityTypeConfiguration<Institution>
{
    public void Configure(EntityTypeBuilder<Institution> builder)
    {
        builder.ToTable("institutions");
        builder.Property(x => x.Slug).HasMaxLength(32);
        builder.HasIndex(x => x.Slug).IsUnique();
        builder.Property(x => x.Name).HasMaxLength(200);
    }
}

internal sealed class DeskConfiguration : IEntityTypeConfiguration<Desk>
{
    public void Configure(EntityTypeBuilder<Desk> builder)
    {
        builder.ToTable("desks");
        builder.Property(x => x.Name).HasMaxLength(100);
        builder.HasIndex(x => new { x.InstitutionId, x.Name }).IsUnique();
        builder.HasIndex(x => x.DeskKeyHash).IsUnique();
        builder.HasOne(x => x.Institution)
            .WithMany(x => x.Desks)
            .HasForeignKey(x => x.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class StaffUserConfiguration : IEntityTypeConfiguration<StaffUser>
{
    public void Configure(EntityTypeBuilder<StaffUser> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_role", "role IN ('clerk', 'admin')");
            table.HasCheckConstraint("ck_users_clerk_has_desk", "role <> 'clerk' OR desk_id IS NOT NULL");
        });
        builder.Property(x => x.Username).HasMaxLength(64);
        builder.HasIndex(x => x.Username).IsUnique();
        builder.Property(x => x.DisplayName).HasMaxLength(200);
        builder.Property(x => x.PasswordHash).HasMaxLength(512);
        builder.Property(x => x.Role).HasConversion(EnumValues.Converter<StaffRole>()).HasMaxLength(16);
        builder.HasOne(x => x.Institution)
            .WithMany()
            .HasForeignKey(x => x.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Desk)
            .WithMany()
            .HasForeignKey(x => x.DeskId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FormTemplateConfiguration : IEntityTypeConfiguration<FormTemplate>
{
    public void Configure(EntityTypeBuilder<FormTemplate> builder)
    {
        builder.ToTable("form_templates", table => table.HasCheckConstraint("ck_form_templates_type", "type IN ('pdf')"));
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Type).HasMaxLength(16);
        builder.Property(x => x.AnalysisResult).HasColumnType("jsonb");
        builder.Property(x => x.AnalyzerVersion).HasMaxLength(64);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.HasOne(x => x.Institution)
            .WithMany()
            .HasForeignKey(x => x.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FormPackageConfiguration : IEntityTypeConfiguration<FormPackage>
{
    public void Configure(EntityTypeBuilder<FormPackage> builder)
    {
        builder.ToTable("form_packages");
        builder.Property(x => x.ServiceName).HasMaxLength(200);
        builder.HasIndex(x => new { x.InstitutionId, x.ServiceName }).IsUnique();
        builder.Property(x => x.RequiredFields).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb");
        builder.HasOne(x => x.Institution)
            .WithMany()
            .HasForeignKey(x => x.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class FormPackageTemplateConfiguration : IEntityTypeConfiguration<FormPackageTemplate>
{
    public void Configure(EntityTypeBuilder<FormPackageTemplate> builder)
    {
        builder.ToTable("form_package_templates");
        builder.HasKey(x => new { x.PackageId, x.TemplateId });
        builder.HasOne(x => x.Package)
            .WithMany(x => x.Templates)
            .HasForeignKey(x => x.PackageId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.Template)
            .WithMany()
            .HasForeignKey(x => x.TemplateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SessionConfiguration : IEntityTypeConfiguration<Session>
{
    public void Configure(EntityTypeBuilder<Session> builder)
    {
        builder.ToTable("sessions", table =>
            table.HasCheckConstraint("ck_sessions_status", "status IN ('waiting', 'received', 'printed', 'expired')"));
        builder.Property(x => x.Status).HasConversion(EnumValues.Converter<SessionStatus>()).HasMaxLength(16);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(x => new { x.DeskId, x.Status });
        builder.HasOne(x => x.Desk)
            .WithMany()
            .HasForeignKey(x => x.DeskId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Package)
            .WithMany()
            .HasForeignKey(x => x.PackageId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SubmissionConfiguration : IEntityTypeConfiguration<Submission>
{
    public void Configure(EntityTypeBuilder<Submission> builder)
    {
        builder.ToTable("submissions");
        builder.Property(x => x.Data).HasColumnType("jsonb");
        builder.Property(x => x.ReceivedAt).HasDefaultValueSql("now()");
        builder.HasIndex(x => x.DeleteAfter);
        builder.HasOne(x => x.Session)
            .WithOne()
            .HasForeignKey<Submission>(x => x.SessionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
