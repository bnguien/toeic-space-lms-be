using ToeicSpace.Classroom.Domain.Enums;

namespace ToeicSpace.Classroom.Application.DTOs.Assignments;

/// <summary>Staff view (Admin, current teacher): drafts included.</summary>
public sealed record ClassAssignmentDto(
    Guid Id,
    Guid ClassId,
    string Title,
    string? Instructions,
    AssignmentKind Kind,
    Guid? SourceId,
    string SourceTitle,
    int QuestionCount,
    int DurationMinutes,
    DateTime AvailableFrom,
    DateTime? DueAt,
    AssignmentStatus Status,
    DateTime? PublishedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int? MaxAttempts = null, DateTime? CloseAt = null, decimal? MaxScore = null);

/// <summary>Student view: published assignments only. Completion is read from the student's own Assessment attempts.</summary>
public sealed record StudentAssignmentDto(
    Guid Id,
    Guid ClassId,
    string Title,
    string? Instructions,
    AssignmentKind Kind,
    Guid? SourceId,
    string SourceTitle,
    int QuestionCount,
    int DurationMinutes,
    DateTime AvailableFrom,
    DateTime? DueAt,
    bool IsOpen,
    int? MaxAttempts,
    bool HasSubmitted, DateTime? CloseAt, decimal? MaxScore, string Availability);

/// <summary>Where the student takes the assignment: an LMS path, or a configured practice app.</summary>
public sealed record AssignmentLaunchDto(string Url);

/// <summary>A published Assessment test or practice set, as read from Assessment when it is linked.</summary>
public sealed record AssessmentSourceDto(AssignmentKind Kind, Guid Id, string Title, int QuestionCount, int DurationMinutes);

/// <summary>
/// A practice assignment draws <see cref="Count"/> random questions of <see cref="Part"/> (1-7) from the chosen
/// <see cref="Levels"/> (1-5, none = every level), never one the class was already given in an earlier practice.
/// </summary>
public sealed record PracticeDrawInput(int Part, IReadOnlyList<int>? Levels, int Count)
{
    public const int MinCount = 5;
    public const int MaxCount = 200;
}

/// <summary>What is left to draw for a class: for the chosen levels, and per level of the Part.</summary>
public sealed record PracticePoolDto(int Available, IReadOnlyList<PracticePoolLevelDto> Levels);

public sealed record PracticePoolLevelDto(int Level, int? TargetScore, int Available);
