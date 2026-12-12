using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class AssignmentStudentResultConfiguration : IEntityTypeConfiguration<AssignmentStudentResult>
{
    public void Configure(EntityTypeBuilder<AssignmentStudentResult> b)
    {
        b.ToTable("AssignmentStudentResults");
        b.HasKey(x => new { x.AssignmentId, x.StudentId });
        b.Property(x => x.Feedback).HasMaxLength(AssignmentStudentResult.FeedbackMaxLength);
        b.HasOne<ClassAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<AssignmentSubmission>().WithMany().HasForeignKey(x => x.EffectiveSubmissionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
