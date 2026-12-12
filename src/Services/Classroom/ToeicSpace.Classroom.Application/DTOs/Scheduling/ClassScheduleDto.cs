using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Scheduling;

public sealed record ClassScheduleDto(
    Guid Id,
    Guid ClassId,
    IReadOnlyList<DayOfWeek> DaysOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    Guid TeacherId,
    SessionMode Mode,
    string TimeZoneId,
    DateOnly EffectiveFrom,
    DateOnly EffectiveTo,
    IReadOnlyList<DateOnly> ExcludeDates,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version);
