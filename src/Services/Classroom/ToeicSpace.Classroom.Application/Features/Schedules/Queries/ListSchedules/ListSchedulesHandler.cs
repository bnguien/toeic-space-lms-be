using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Queries.ListSchedules;

public sealed class ListSchedulesHandler(IClassSchedulingService scheduling)
    : IRequestHandler<ListSchedulesQuery, IReadOnlyList<ClassScheduleDto>>
{
    public async Task<IReadOnlyList<ClassScheduleDto>> Handle(ListSchedulesQuery r, CancellationToken ct) =>
        [.. (await scheduling.SchedulesAsync(r.ClassId, ct)).Select(schedule => schedule.ToDto())];
}
