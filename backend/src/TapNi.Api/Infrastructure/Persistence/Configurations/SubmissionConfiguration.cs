using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TapNi.Api.Infrastructure.Persistence;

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
