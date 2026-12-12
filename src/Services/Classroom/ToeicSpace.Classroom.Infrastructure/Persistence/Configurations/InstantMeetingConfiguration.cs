using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class InstantMeetingConfiguration : IEntityTypeConfiguration<InstantMeeting>
{
    public void Configure(EntityTypeBuilder<InstantMeeting> builder)
    {
        builder.ToTable("InstantMeetings");
        builder.HasKey(x => x.Id);
        builder.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TeacherReadModel>().WithMany().HasForeignKey(x => x.TeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(x => x.SpaceName).HasMaxLength(256);
        builder.Property(x => x.MeetingUrl).HasMaxLength(512);
        builder.Property(x => x.EndedAt).IsConcurrencyToken();
        builder.Property(x => x.MeetingUrl).IsConcurrencyToken();
        // MySQL permits multiple NULLs in a unique index. Reserve before calling Google.
        builder.Property<Guid?>("OpenClassId")
            .HasComputedColumnSql("IF(`EndedAt` IS NULL, `ClassId`, NULL)", stored: true);
        builder.HasIndex("OpenClassId").IsUnique();
        builder.HasIndex(x => new { x.ClassId, x.CreatedAt });
    }
}
