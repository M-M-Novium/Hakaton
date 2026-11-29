using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

internal sealed class FormTemplateConfiguration : IEntityTypeConfiguration<FormTemplate>
{
    public void Configure(EntityTypeBuilder<FormTemplate> builder)
    {
        builder.ToTable("form_templates", table =>
            table.HasCheckConstraint("ck_form_templates_status", "status IN ('draft', 'confirmed')"));
        builder.Property(x => x.Name).HasMaxLength(200);
        builder.Property(x => x.Status).HasConversion(EnumValues.Converter<TemplateStatus>()).HasMaxLength(16);
        builder.Property(x => x.Mapping).HasColumnType("jsonb");
        builder.Property(x => x.AnalyzerVersion).HasMaxLength(64);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
        builder.HasOne(x => x.Institution)
            .WithMany()
            .HasForeignKey(x => x.InstitutionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
