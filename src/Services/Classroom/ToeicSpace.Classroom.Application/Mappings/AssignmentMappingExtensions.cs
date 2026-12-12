using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.DTOs.Gradebook;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Mappings;

public static class AssignmentMappingExtensions
{
    internal static void ApplyAssessmentSource(this ClassAssignment assignment, AssessmentSourceDto source)
    {
        assignment.Kind = source.Kind;
        assignment.SourceId = source.Id;
        assignment.SourceTitle = source.Title;
        assignment.QuestionCount = source.QuestionCount;
        assignment.DurationMinutes = source.DurationMinutes;
    }

    public static ClassAssignmentDto ToDto(this ClassAssignment x) =>
        new(x.Id, x.ClassId, x.Title, x.Instructions, x.Kind, x.SourceId, x.SourceTitle, x.QuestionCount,
            x.DurationMinutes, Utc(x.AvailableFrom), Utc(x.DueAt), x.Status,
            Utc(x.PublishedAt), Utc(x.CreatedAt), Utc(x.UpdatedAt), x.MaxAttempts, Utc(x.CloseAt), x.MaxScore);

    public static StudentAssignmentDto ToStudentDto(this ClassAssignment x, DateTime now, bool hasSubmitted) =>
        new(x.Id, x.ClassId, x.Title, x.Instructions, x.Kind, x.SourceId, x.SourceTitle, x.QuestionCount,
            x.DurationMinutes, Utc(x.AvailableFrom), Utc(x.DueAt), x.IsOpenAt(now), x.MaxAttempts, hasSubmitted, Utc(x.CloseAt), x.MaxScore,
            x.IsClosedAt(now) ? "Closed" : x.IsOpenAt(now) ? "Open" : "NotYetOpen");

    public static ClassAssignmentRef ToGradebookRef(this ClassAssignment x) =>
        new(x.Id, x.ClassId, x.Title, x.Kind, x.SourceId.GetValueOrDefault(), Utc(x.AvailableFrom), Utc(x.DueAt),
            RequiresPublication: x.Kind != AssignmentKind.PracticeSet, CloseAt: Utc(x.CloseAt), MaxScore: x.Kind == AssignmentKind.FileAssignment ? x.MaxScore ?? 100m : null);

    // MySQL returns DateTimeKind.Unspecified; values are stored as UTC.
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
