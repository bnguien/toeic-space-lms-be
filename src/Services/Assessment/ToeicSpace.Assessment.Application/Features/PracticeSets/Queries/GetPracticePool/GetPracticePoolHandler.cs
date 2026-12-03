using ToeicSpace.Assessment.Application.DTOs.PracticeSets;
using ToeicSpace.Assessment.Application.Interfaces.Security;
using ToeicSpace.Assessment.Application.Services;

namespace ToeicSpace.Assessment.Application.Features.PracticeSets.Queries.GetPracticePool;

public sealed class GetPracticePoolHandler(PracticePool pool, ICurrentUserService currentUser)
    : IRequestHandler<GetPracticePoolQuery, PracticePoolDto>
{
    public async Task<PracticePoolDto> Handle(GetPracticePoolQuery request, CancellationToken cancellationToken)
    {
        PracticeSetAuthorization.EnsureCanCreate(currentUser);
        var snapshot = await pool.ReadAsync(request.Part, request.ExcludeSetIds ?? [], cancellationToken);
        return snapshot.ToDto(request.Levels ?? []);
    }
}
