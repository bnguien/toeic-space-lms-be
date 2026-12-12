using ToeicSpace.Classroom.Application.DTOs.Scheduling;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Queries.GetSchedule;

public sealed record GetScheduleQuery(Guid Id) : IRequest<ClassScheduleDto>;
