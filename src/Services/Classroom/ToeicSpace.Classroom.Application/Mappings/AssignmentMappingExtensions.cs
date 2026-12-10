using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Domain.Entities;

namespace ToeicSpace.Classroom.Application.Mappings;

public static class AssignmentMappingExtensions
{
    public static ClassAssignmentDto ToDto(this ClassAssignment x) =>
        new(x.Id, x.ClassId, x.Title, x.Instructions, x.Kind, x.SourceId, x.SourceTitle, x.QuestionCount,
            x.DurationMinutes, Utc(x.AvailableFrom), Utc(x.DueAt), x.Status,
            Utc(x.PublishedAt), Utc(x.CreatedAt), Utc(x.UpdatedAt));

    public static StudentAssignmentDto ToStudentDto(this ClassAssignment x, DateTime now) =>
        new(x.Id, x.ClassId, x.Title, x.Instructions, x.Kind, x.SourceId, x.SourceTitle, x.QuestionCount,
            x.DurationMinutes, Utc(x.AvailableFrom), Utc(x.DueAt), x.IsOpenAt(now));

    // MySQL returns DateTimeKind.Unspecified; values are stored as UTC.
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static DateTime? Utc(DateTime? value) => value is { } v ? Utc(v) : null;
}
