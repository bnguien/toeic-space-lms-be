using ToeicSpace.Assessment.Application.DTOs.Attempts;
using ToeicSpace.Assessment.Application.Interfaces.Persistence;
using ToeicSpace.Assessment.Application.Services.Attempts;

namespace ToeicSpace.Assessment.Application.Features.Attempts.Queries.GetAssignmentAttemptUsage;

public sealed class GetAssignmentAttemptUsageHandler(IAssessmentDbContext db, AttemptAccess access)
    : IRequestHandler<GetAssignmentAttemptUsageQuery, AssignmentAttemptUsageDto>
{
    public async Task<AssignmentAttemptUsageDto> Handle(GetAssignmentAttemptUsageQuery request, CancellationToken ct)
    {
        return await db.ExecuteAttemptReadAsync(async () =>
        {
            var attempts = db.ToeicAttempts.AsNoTracking()
                .Where(a => a.UserId == request.StudentId && a.AssignmentId == request.AssignmentId);
            var used = await attempts.CountAsync(ct);
            var cutoff = access.Now.AddDays(-AttemptAccess.RetentionDays);
            var activeId = await attempts.Where(a => a.Status == AttemptStatus.InProgress &&
                    (a.Mode == AttemptMode.FullTest || a.LastActivityAt > cutoff))
                .Select(a => (Guid?)a.Id).SingleOrDefaultAsync(ct);
            return new AssignmentAttemptUsageDto(used, activeId);
        }, ct);
    }
}
