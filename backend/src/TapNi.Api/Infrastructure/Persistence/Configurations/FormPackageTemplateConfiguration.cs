using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
