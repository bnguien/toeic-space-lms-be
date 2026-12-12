namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.DownloadAssignmentFile;

public sealed record DownloadAssignmentFileQuery(Guid ClassId, Guid AssignmentId, Guid FileId, Guid Actor, bool Staff, bool Admin) : IRequest<string>;
