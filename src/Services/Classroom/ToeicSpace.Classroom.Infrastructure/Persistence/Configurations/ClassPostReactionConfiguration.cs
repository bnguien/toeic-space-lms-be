using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassPostReactionConfiguration : IEntityTypeConfiguration<ClassPostReaction>
{
    public void Configure(EntityTypeBuilder<ClassPostReaction> b)
    {
        b.ToTable("ClassPostReactions");
        b.HasKey(x => new { x.PostId, x.UserId });
        b.HasOne<ClassPost>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Restrict);
    }
}
