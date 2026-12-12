using ToeicSpace.Classroom.Application.DTOs.Gradebook;

namespace ToeicSpace.Classroom.Application.Features.Gradebook;

internal sealed record GradebookSnapshot(
    GradebookClassInfo Class,
    IReadOnlyList<GradebookStudent> Roster,
    IReadOnlyList<ClassAssignmentRef> Assignments,
    IReadOnlyList<AssessmentAttempt> Attempts,
    IReadOnlyList<FileGradebookEntry> FileResults,
    IReadOnlyDictionary<Guid, AttendanceCounts> Attendance,
    IReadOnlySet<Guid> Published);
