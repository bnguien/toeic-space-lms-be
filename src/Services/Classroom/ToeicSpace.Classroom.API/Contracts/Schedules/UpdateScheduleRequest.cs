using ToeicSpace.Classroom.Application.DTOs.Scheduling;

namespace ToeicSpace.Classroom.API.Contracts.Schedules;

public sealed record UpdateScheduleRequest(ScheduleInput Input, int ExpectedVersion);
