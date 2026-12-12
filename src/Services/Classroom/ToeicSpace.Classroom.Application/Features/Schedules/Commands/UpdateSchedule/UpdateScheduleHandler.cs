using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Application.Interfaces.Services;
using ToeicSpace.Classroom.Application.Mappings;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Commands.UpdateSchedule;

public sealed class UpdateScheduleHandler(IClassSchedulingService scheduling)
    : IRequestHandler<UpdateScheduleCommand, (ClassScheduleDto Schedule, SessionOperationResult Sessions)>
{
    public async Task<(ClassScheduleDto Schedule, SessionOperationResult Sessions)> Handle(UpdateScheduleCommand r, CancellationToken ct)
    {
        var (schedule, sessions) = await scheduling.UpdateScheduleAsync(r.Id, r.Input, r.ExpectedVersion, r.ActorId, ct);
        return (schedule.ToDto(), sessions);
    }
}
