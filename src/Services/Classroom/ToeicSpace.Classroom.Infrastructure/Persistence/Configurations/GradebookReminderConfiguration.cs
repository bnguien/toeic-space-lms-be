using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Configurations;

public sealed class GradebookReminderConfiguration : IEntityTypeConfiguration<GradebookReminder>
{
    public void Configure(EntityTypeBuilder<GradebookReminder> b)
    {
        b.ToTable("GradebookReminders");
        b.HasKey(x => new { x.ClassId, x.AssignmentId, x.StudentId });
        b.HasOne<Class>().WithMany().HasForeignKey(x => x.ClassId).OnDelete(DeleteBehavior.Restrict);
    }
}
