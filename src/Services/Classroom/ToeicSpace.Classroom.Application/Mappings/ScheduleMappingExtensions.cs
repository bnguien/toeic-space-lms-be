using ToeicSpace.Classroom.Application.DTOs.Scheduling;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Mappings;

public static class ScheduleMappingExtensions
{
    public static ClassScheduleDto ToDto(this ClassSchedule schedule) => new(
        schedule.Id, schedule.ClassId, [.. schedule.DaysOfWeek], schedule.StartTime, schedule.EndTime,
        schedule.TeacherId, schedule.Mode, schedule.TimeZoneId, schedule.EffectiveFrom, schedule.EffectiveTo,
        [.. schedule.ExcludeDates], schedule.CreatedAt, schedule.UpdatedAt, schedule.Version);
}
