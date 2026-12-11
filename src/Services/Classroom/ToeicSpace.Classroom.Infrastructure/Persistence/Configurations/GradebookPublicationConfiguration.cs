using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class GradebookPublicationConfiguration : IEntityTypeConfiguration<GradebookPublication>
{
    public void Configure(EntityTypeBuilder<GradebookPublication> b)
    {
        b.ToTable("GradebookPublications");
        b.HasKey(x => new { x.ClassId, x.AssignmentId });
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
    }
}
