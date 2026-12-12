using System.ComponentModel.DataAnnotations;

namespace ToeicSpace.Assessment.API.Contracts;

public sealed record AssignmentAttemptRequest(Guid AssignmentId, Guid StudentId, Guid SourceId,
    AttemptSourceKind Kind, [Range(1, int.MaxValue)] int? MaxAttempts);
