using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassPostConfiguration : IEntityTypeConfiguration<ClassPost>
{
    public void Configure(EntityTypeBuilder<ClassPost> b)
    {
        b.ToTable("ClassPosts");
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.PostType).HasMaxLength(24);
        b.Property(x => x.Title).HasMaxLength(200);
        b.Property(x => x.Content).HasMaxLength(10000);
        b.Property(x => x.SourceEventId).HasMaxLength(128);
        b.HasIndex(x => new { x.ClassId, x.SourceEventId }).IsUnique();
        b.HasIndex(x => new { x.ClassId, x.DeletedAt, x.IsPinned, x.PinnedAt, x.CreatedAt, x.Id })
            .HasDatabaseName("IX_ClassPosts_Feed");
        b.Property(x => x.Version).IsConcurrencyToken();
        b.HasQueryFilter(x => x.DeletedAt == null);
    }
}
