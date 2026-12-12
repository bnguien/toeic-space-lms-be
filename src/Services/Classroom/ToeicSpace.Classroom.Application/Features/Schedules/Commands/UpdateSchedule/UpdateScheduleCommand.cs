using ToeicSpace.Classroom.Application.DTOs.Scheduling;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Commands.UpdateSchedule;

public sealed record UpdateScheduleCommand(Guid Id, ScheduleInput Input, int ExpectedVersion, Guid ActorId)
    : IRequest<(ClassScheduleDto Schedule, SessionOperationResult Sessions)>;
