using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassroomMaterialConfiguration : IEntityTypeConfiguration<ClassroomMaterial>
{
    public void Configure(EntityTypeBuilder<ClassroomMaterial> b)
    {
        b.ToTable("ClassroomMaterials");
        b.HasKey(x => x.Id);
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.Kind).HasMaxLength(16).IsRequired();
        b.Property(x => x.ObjectKey).HasMaxLength(512);
        b.Property(x => x.ExternalUrl).HasMaxLength(2048);
        b.Property(x => x.FileName).HasMaxLength(255);
        b.Property(x => x.ContentType).HasMaxLength(128);
        b.Property(x => x.Status).HasMaxLength(16).IsRequired();
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ClassSession>().WithMany().HasForeignKey(x => x.ClassSessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ClassId, x.Status, x.CreatedAt });
        b.HasIndex(x => new { x.ClassSessionId, x.Status });
    }
}
