using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
