namespace ToeicSpace.Classroom.Application.DTOs.Gradebook;

/// <summary>Submission metadata and the selected score state, without private feedback or file paths.</summary>
public sealed record FileGradebookEntry(Guid AssignmentId, Guid StudentId, Guid SubmissionId, int Version,
    DateTime SubmittedAt, bool IsLate, decimal? Score, bool IsEffective, bool IsPublished);
