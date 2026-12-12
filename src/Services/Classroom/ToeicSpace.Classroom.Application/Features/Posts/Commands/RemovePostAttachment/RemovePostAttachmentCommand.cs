namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.RemovePostAttachment;

public sealed record RemovePostAttachmentCommand(Guid ClassId, PostActor Actor, Guid PostId, Guid AttachmentId) : IRequest<Unit>;
