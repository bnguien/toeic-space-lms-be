using ToeicSpace.Classroom.Application.DTOs.Assignments;
using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.Classroom.Domain.Entities;
using ToeicSpace.Classroom.Domain.Enums;
using ToeicSpace.Classroom.Domain.Exceptions;

namespace ToeicSpace.Classroom.Application.Features.Assignments;

internal static class AssignmentSource
{
    public static void Apply(ClassAssignment entity, AssessmentSourceDto source)
    {
        entity.Kind = source.Kind;
        entity.SourceId = source.Id;
        entity.SourceTitle = source.Title;
        entity.QuestionCount = source.QuestionCount;
        entity.DurationMinutes = source.DurationMinutes;
    }

    /// <summary>Practice sets the class already got (drafts included): their questions are not drawn again.</summary>
    public static async Task<IReadOnlyList<Guid>> UsedPracticeSetsAsync(
        IClassAssignmentRepository assignments, Guid classId, CancellationToken ct) =>
        (await assignments.ListAsync(classId, publishedOnly: false, ct))
        .Where(assignment => assignment.Kind == AssignmentKind.PracticeSet)
        .Select(assignment => assignment.SourceId)
        .Distinct()
        .ToList();

    public static ClassRuleException Unavailable() =>
        new("assignment_source_unavailable", "The test or practice set does not exist or is not published.");
}
