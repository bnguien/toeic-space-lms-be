using ToeicSpace.Classroom.Application.DTOs.Scheduling;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Queries.ListSchedules;

public sealed record ListSchedulesQuery(Guid ClassId) : IRequest<IReadOnlyList<ClassScheduleDto>>;
