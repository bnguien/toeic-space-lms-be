using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassPostReplyConfiguration : IEntityTypeConfiguration<ClassPostReply>
{
    public void Configure(EntityTypeBuilder<ClassPostReply> b)
    {
        b.ToTable("ClassPostReplies");
        b.Property(x => x.Content).HasMaxLength(3000);
        b.HasIndex(x => new { x.PostId, x.DeletedAt, x.CreatedAt, x.Id });
        b.HasQueryFilter(x => x.DeletedAt == null);
        b.Property(x => x.DeletedAt).IsConcurrencyToken();
        b.HasOne<ClassPost>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Restrict);
    }
}
