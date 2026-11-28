using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
