using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.UpdatePost;

public sealed record UpdatePostCommand(Guid ClassId, ClassroomActor Actor, Guid PostId, string? Title, string? Content) : IRequest<Unit>;
