using ToeicSpace.Classroom.Application.DTOs.TeacherStats;

namespace ToeicSpace.Classroom.Application.Features.TeacherStats.Queries.GetTeacherClassSummaries;

public sealed record GetTeacherClassSummariesQuery(Guid TeacherId) : IRequest<IReadOnlyList<TeacherClassSummaryDto>>;
