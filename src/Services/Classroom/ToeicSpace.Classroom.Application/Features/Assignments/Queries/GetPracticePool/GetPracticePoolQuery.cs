using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.GetPracticePool;

/// <summary>How many questions of a Part can still be drawn for the class, overall and per level.</summary>
public sealed record GetPracticePoolQuery(Guid ClassId, int Part, IReadOnlyList<int> Levels, Guid ActorId, bool IsAdmin)
    : IRequest<PracticePoolDto>;
