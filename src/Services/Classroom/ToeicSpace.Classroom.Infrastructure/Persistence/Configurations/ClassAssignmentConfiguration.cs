using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class ClassAssignmentConfiguration : IEntityTypeConfiguration<ClassAssignment>
{
    public void Configure(EntityTypeBuilder<ClassAssignment> b)
    {
        b.ToTable("ClassAssignments", t => t.HasCheckConstraint("CK_ClassAssignment_MaxAttempts",
            "`MaxAttempts` IS NULL OR `MaxAttempts` > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Revision).IsConcurrencyToken();
        b.Property(x => x.MaxScore).HasPrecision(7, 2);
        b.Property(x => x.Title).HasMaxLength(ClassAssignment.TitleMaxLength).IsRequired();
        b.Property(x => x.Instructions).HasMaxLength(ClassAssignment.InstructionsMaxLength);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(16).IsRequired();
        b.Property(x => x.SourceTitle).HasMaxLength(300).IsRequired();
        b.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        // SourceId points into the Assessment database: no foreign key across services.
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ClassId, x.Status, x.DueAt });
        b.HasIndex(x => new { x.Kind, x.SourceId });
    }
}
