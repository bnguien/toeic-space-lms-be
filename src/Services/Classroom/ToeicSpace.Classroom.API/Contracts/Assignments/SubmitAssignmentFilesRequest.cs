namespace ToeicSpace.Classroom.API.Contracts.Assignments;

public sealed record SubmitAssignmentFilesRequest(Guid RequestId, Guid[] FileIds);
