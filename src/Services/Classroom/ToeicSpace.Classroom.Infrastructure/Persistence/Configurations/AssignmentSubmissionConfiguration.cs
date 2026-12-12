using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> b)
    {
        b.ToTable("AssignmentSubmissions");
        b.Property(x => x.Score).HasPrecision(7, 2);
        b.Property(x => x.Feedback).HasMaxLength(AssignmentStudentResult.FeedbackMaxLength);
        b.HasOne<ClassAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AssignmentId, x.StudentId, x.Version }).IsUnique();
        b.HasIndex(x => new { x.AssignmentId, x.StudentId, x.RequestId }).IsUnique();
    }
}
