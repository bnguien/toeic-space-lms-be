using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Queries.DownloadPostAttachment;

public sealed record DownloadPostAttachmentQuery(Guid ClassId, ClassroomActor Actor, Guid PostId, Guid AttachmentId) : IRequest<string>;
