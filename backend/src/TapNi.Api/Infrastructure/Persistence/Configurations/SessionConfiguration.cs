using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
