using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.TeacherStats;

/// <summary>Teaching figures over a period (null bounds = all time) for one class or all current classes.</summary>
public sealed record TeachingStatsDto(
    DateTime? From,
    DateTime? To,
    int ClassCount,
    int StudentCount,
    SessionCountsDto Sessions,
    int MinutesTaught,
    AttendanceCountsDto Attendance,
    AssignmentCountsDto Assignments);

/// <summary>Taught = completed, or scheduled and already ended. Planned excludes cancelled sessions.</summary>
public sealed record SessionCountsDto(int Planned, int Taught, int Upcoming, int Cancelled);

public sealed record AttendanceCountsDto(int Present, int Late, int Absent, int Excused)
{
    public int Recorded => Present + Late + Absent + Excused;
}

/// <summary>Published assignments opened (<c>AvailableFrom</c>) and due (<c>DueAt</c>) inside the period.</summary>
public sealed record AssignmentCountsDto(int Given, int Due);

/// <summary>Quick figures for a class card.</summary>
public sealed record TeacherClassSummaryDto(
    Guid ClassId,
    string Code,
    string Name,
    string? Description,
    ClassStatus Status,
    DateOnly? StartDate,
    DateOnly? EndDate,
    int StudentCount,
    int SessionsPlanned,
    int SessionsTaught,
    DateTime? NextSessionAt,
    int AssignmentsPublished,
    int AssignmentsOpen);
