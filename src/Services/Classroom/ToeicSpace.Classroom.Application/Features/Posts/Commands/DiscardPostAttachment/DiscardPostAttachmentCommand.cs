using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DiscardPostAttachment;

public sealed record DiscardPostAttachmentCommand(Guid ClassId, ClassroomActor Actor, Guid AttachmentId) : IRequest<Unit>;
