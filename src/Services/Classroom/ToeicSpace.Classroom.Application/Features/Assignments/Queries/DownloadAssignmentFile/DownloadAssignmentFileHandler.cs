using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Assignments.Queries.DownloadAssignmentFile;

public sealed class DownloadAssignmentFileHandler(AssignmentWorkService work) : IRequestHandler<DownloadAssignmentFileQuery, string>
{
    public Task<string> Handle(DownloadAssignmentFileQuery request, CancellationToken ct) =>
        work.DownloadAsync(request.ClassId, request.AssignmentId, request.FileId, request.Actor, request.Staff, request.Admin, ct);
}
