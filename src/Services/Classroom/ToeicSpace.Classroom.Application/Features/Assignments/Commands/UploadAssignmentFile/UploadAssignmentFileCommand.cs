using ToeicSpace.Classroom.Application.DTOs.Assignments;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Commands.UploadAssignmentFile;

public sealed record UploadAssignmentFileCommand(Guid ClassId, Guid AssignmentId, Guid Actor, bool Staff, bool Admin, string FileName, string ContentType, long Size, Stream Content) : IRequest<AssignmentFileDto>;
