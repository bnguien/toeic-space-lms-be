namespace ToeicSpace.Classroom.API.Contracts.Enrollments;

public sealed record EnrollmentConflictRequest(IReadOnlyList<Guid> StudentIds);
