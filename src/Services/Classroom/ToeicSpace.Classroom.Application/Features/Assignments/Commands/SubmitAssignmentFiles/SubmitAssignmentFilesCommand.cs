using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.SubmitAssignmentFiles;

public sealed record SubmitAssignmentFilesCommand(Guid ClassId, Guid AssignmentId, Guid StudentId, Guid RequestId, Guid[] FileIds) : IRequest<AssignmentSubmissionDto>;
