using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
