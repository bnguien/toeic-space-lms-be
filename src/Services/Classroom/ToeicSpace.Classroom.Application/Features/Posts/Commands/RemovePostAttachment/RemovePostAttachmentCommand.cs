using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;

public sealed record RemovePostAttachmentCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, Guid AttachmentId) : IRequest<Unit>;
