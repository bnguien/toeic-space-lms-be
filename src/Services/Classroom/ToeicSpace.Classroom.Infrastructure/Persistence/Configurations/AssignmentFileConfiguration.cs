using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class AssignmentFileConfiguration : IEntityTypeConfiguration<AssignmentFile>
{
    public void Configure(EntityTypeBuilder<AssignmentFile> b)
    {
        b.ToTable("AssignmentFiles");
        b.Property(x => x.FileName).HasMaxLength(255);
        b.Property(x => x.ObjectKey).HasMaxLength(512);
        b.Property(x => x.ContentType).HasMaxLength(160);
        b.HasIndex(x => new { x.AssignmentId, x.UploadedBy, x.IsInstruction, x.SubmissionId });
        b.HasOne<ClassAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AssignmentSubmission>().WithMany(x => x.Files).HasForeignKey(x => x.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
