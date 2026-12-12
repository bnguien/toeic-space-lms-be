using ToeicSpace.Classroom.Application.Interfaces.Repositories;
using ToeicSpace.BuildingBlocks.Storage.Abstractions;
using ToeicSpace.Classroom.Application.Services;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.DownloadPostAttachment;

public sealed class DownloadPostAttachmentHandler(PostAccess access, IPostRepository posts, IObjectStorageService storage)
    : IRequestHandler<DownloadPostAttachmentQuery, string>
{
    public async Task<string> Handle(DownloadPostAttachmentQuery r, CancellationToken ct)
    {
        var post = await access.RequireAsync(r.ClassId, r.PostId, r.Actor, ct);
        var files = await posts.FilesAsync(post.Id, ct);
        var file = files.SingleOrDefault(x => x.Id == r.AttachmentId && x.ClassId == r.ClassId)
            ?? throw PostRules.Missing();
        return await storage.GenerateDownloadUrlAsync(file.ObjectKey, file.FileName, TimeSpan.FromMinutes(5), ct);
    }
}
