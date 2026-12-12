using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Commands.CreateSchedule;

public sealed class CreateScheduleHandler(IClassSchedulingService scheduling)
    : IRequestHandler<CreateScheduleCommand, ClassScheduleDto>
{
    public async Task<ClassScheduleDto> Handle(CreateScheduleCommand r, CancellationToken ct) =>
        (await scheduling.CreateScheduleAsync(r.Input, r.ActorId, ct)).ToDto();
}
