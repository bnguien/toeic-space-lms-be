namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;

public sealed record DiscardPostAttachmentCommand(Guid ClassId, PostActor Actor, Guid AttachmentId) : IRequest<Unit>;
