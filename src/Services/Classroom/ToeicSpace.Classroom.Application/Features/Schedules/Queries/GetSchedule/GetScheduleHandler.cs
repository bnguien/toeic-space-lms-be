using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Queries.GetSchedule;

public sealed class GetScheduleHandler(IClassSchedulingService scheduling) : IRequestHandler<GetScheduleQuery, ClassScheduleDto>
{
    public async Task<ClassScheduleDto> Handle(GetScheduleQuery r, CancellationToken ct) => (await scheduling.GetScheduleAsync(r.Id, ct)).ToDto();
}
