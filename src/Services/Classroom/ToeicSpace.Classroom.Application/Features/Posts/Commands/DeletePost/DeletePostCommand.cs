using ToeicSpace.Classroom.Application.Common.Authorization;

namespace ToeicSpace.Classroom.Application.Features.Posts.Commands.DeletePost;

public sealed record DeletePostCommand(Guid ClassId, ClassroomActor Actor, Guid PostId) : IRequest<Unit>;
