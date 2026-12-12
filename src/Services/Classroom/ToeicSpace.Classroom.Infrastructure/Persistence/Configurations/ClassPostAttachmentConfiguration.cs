using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassPostAttachmentConfiguration : IEntityTypeConfiguration<ClassPostAttachment>
{
    public void Configure(EntityTypeBuilder<ClassPostAttachment> b)
    {
        b.ToTable("ClassPostAttachments");
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.FileName).HasMaxLength(255);
        b.Property(x => x.ObjectKey).HasMaxLength(512);
        b.Property(x => x.ContentType).HasMaxLength(128);
        b.Property(x => x.Status).HasMaxLength(16).IsConcurrencyToken();
        b.Property(x => x.PostId).IsConcurrencyToken();
        b.HasIndex(x => new { x.Status, x.CreatedAt });
        b.HasIndex(x => x.ObjectKey).IsUnique();
        b.HasOne<ClassPost>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Restrict);
    }
}
