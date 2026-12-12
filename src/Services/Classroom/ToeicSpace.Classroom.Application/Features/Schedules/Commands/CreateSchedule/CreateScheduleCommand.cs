using ToeicSpace.Classroom.Application.DTOs.Scheduling;

namespace ToeicSpace.Classroom.Application.Features.Schedules.Commands.CreateSchedule;

public sealed record CreateScheduleCommand(ScheduleInput Input, Guid ActorId) : IRequest<ClassScheduleDto>;
